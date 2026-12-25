using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using System.Text.Json;
using MTGEngine.Core;

namespace MTGEngine.Agents.Evaluation;

/// <summary>
/// A learned player's judgment of a decision, all its plans at once: who wins from here, and what each plan is worth.
/// Trained by <c>tools/model/policy.py</c> on recorded games (the network is <c>policynet.py</c>'s), written by
/// <c>policyexport.py</c>; here only carried out, in plain C# so it runs wherever the engine does. A card it was never
/// trained on is read by its state alone.
/// </summary>
public sealed class PolicyModel
{
    const int Heads = 4, MostCards = 96, MostStacked = 8;

    readonly Dictionary<string, int> _names;
    readonly int _width;
    readonly float[] _mean, _std, _card, _zone, _step, _stacked, _places, _kind, _ability, _mode, _says;
    readonly Dense _state1, _state2, _host, _blocked, _board, _aimed, _wins, _source, _target, _attacker, _pair, _worth;
    readonly Norm _after, _finish;
    readonly Dense _heard, _straight;
    readonly Layer[] _body, _across;

    public IReadOnlyList<string> Features { get; }

    /// <summary>Whether it was trained on games with this card.</summary>
    public bool Knows(string card) => _names.ContainsKey(card);

    /// <summary>Whether it goes by what the judges say of the position each plan leaves behind (<see cref="PolicyInput.Option.Words"/>). Without them it still answers, but it knows less.</summary>
    public bool Hears => _heard is not null;

    sealed record File(string Kind, int Width, string[] Cards, string[] Features, Dictionary<string, string> Tensors);

    sealed record Layer(Norm Before, Dense Query, Dense KeyValue, Dense Join, Norm Between, Dense Up, Dense Down);

    /// <summary>The model written by <c>policyexport.py</c>.</summary>
    public static PolicyModel Load(string path) => FromJson(System.IO.File.ReadAllText(path));

    public static PolicyModel FromJson(string json) =>
        new(JsonSerializer.Deserialize<File>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web)) is { Kind: "policymodel" } file ? file : throw new FormatException("not a policy model"));

    PolicyModel(File file)
    {
        float[] Read(string name)
        {
            var bytes = Convert.FromBase64String(file.Tensors.TryGetValue(name, out var text) ? text : throw new FormatException($"the model has no {name}"));
            var values = new float[bytes.Length / 4];
            for (var i = 0; i < values.Length; i++)
                values[i] = BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(4 * i));
            return values;
        }
        Dense Dense(string name) => new(Read(name + ".weight"), file.Tensors.ContainsKey(name + ".bias") ? Read(name + ".bias") : null, file.Width);
        Norm Norm(string name) => new(Read(name + ".weight"), Read(name + ".bias"));
        Layer[] Layers(string name) => [.. Enumerable.Range(0, 99).Select(i => $"{name}.{i}.").TakeWhile(at => file.Tensors.ContainsKey(at + "before.weight"))
            .Select(at => new Layer(Norm(at + "before"), Dense(at + "query"), Dense(at + "keyvalue"), Dense(at + "join"), Norm(at + "between"), Dense(at + "up"), Dense(at + "down")))];

        Features = file.Features;
        _width = file.Width;
        // (0 is a card it doesn't know, which has a vector of its own, learned from cards hidden from it.)
        _names = file.Cards.Select((x, i) => (x, i)).Where(x => x.i > 0).ToDictionary(x => x.x, x => x.i);
        (_mean, _std) = (Read("mean"), Read("std"));
        (_card, _zone, _step, _stacked, _places) = (Read("card.weight"), Read("zone.weight"), Read("step.weight"), Read("stacked.weight"), Read("places.weight"));
        (_kind, _ability, _mode, _says) = (Read("kind.weight"), Read("ability.weight"), Read("mode.weight"), Read("says.weight"));
        (_state1, _state2, _host, _blocked, _board, _aimed) = (Dense("state.0"), Dense("state.2"), Dense("host"), Dense("blocked"), Dense("board"), Dense("aimed"));
        (_after, _wins, _source, _target, _attacker, _pair, _finish, _worth) = (Norm("after"), Dense("wins"), Dense("source"), Dense("target"), Dense("attacker"), Dense("pair"), Norm("finish"), Dense("worth"));
        (_body, _across) = (Layers("body"), Layers("across"));
        if (file.Tensors.ContainsKey("heard.weight"))
            (_heard, _straight) = (Dense("heard"), new(Read("straight.weight"), null, 1));
        if (_mean.Length != Features.Count || _card.Length != file.Cards.Length * _width || _width % Heads != 0 || _body.Length == 0 || _across.Length == 0)
            throw new FormatException("the model's parts don't fit together");
    }

    /// <summary>
    /// <c>Value</c>: the chance that the player wins. <c>Options</c>: for each of the plans, in their order, the chance with that plan;
    /// the differences between them are what was trained, so compare them with each other, not with another position's.
    /// Safe to call from several threads at once.
    /// </summary>
    public (double Value, double[] Options) Evaluate(GameState state, PlayerId player, IReadOnlyList<Search.Plan> plans, ImmutableList<LegalAction> actions) =>
        Evaluate(PolicyInput.Of(state, player, plans, actions));

    /// <summary>The chance that the player wins, with no plans to weigh: for the position a rollout ends in.</summary>
    public double Value(GameState state, PlayerId player) => Evaluate(state, player, [], []).Value;

    public (double Value, double[] Options) Evaluate(PolicyInput input)
    {
        var (wins, worth) = Raw(input);
        var value = 1 / (1 + Math.Exp(-wins));
        if (worth.Length == 0)
            return (value, []);
        // As it is trained: a difference of 4 in log-odds is one in chance (the slope at an even game), about the value.
        var mean = worth.Average();
        return (value, [.. worth.Select(x => value + (x - mean) / 4)]);
    }

    /// <summary>The network's own answers: the log-odds of winning, and each option's worth.</summary>
    public (float Wins, float[] Worth) Raw(PolicyInput input)
    {
        var width = _width;
        var (cards, stack) = (Math.Min(input.Cards.Count, MostCards), Math.Min(input.Stack.Count, MostStacked));
        int Name(string card) => card is null ? 0 : _names.GetValueOrDefault(card);
        // What a link points at: a card, or the player, the opponent, anything else.
        int Spot(int place) => place >= cards ? cards + 2 : place >= 0 ? place : cards - 1 - Math.Max(place, -3);

        // Each card as it is on its own, then the three that stand for what isn't one.
        var scratch = Scratch.Clean();
        var plain = scratch.Take((cards + 3) * width);
        Span<float> state = stackalloc float[11];
        var middle = scratch.Take(_state1.Outputs);
        var attacking = new bool[cards];
        var blocks = new int[cards];
        Array.Fill(blocks, -1);
        foreach (var (attacker, blockers) in input.Combat)
        {
            if (attacker >= 0 && attacker < cards)
                attacking[attacker] = true;
            foreach (var b in blockers)
                if (b >= 0 && b < cards)
                    blocks[b] = attacker;
        }
        for (var n = 0; n < cards; n++)
        {
            var card = input.Cards[n];
            var zone = card.Zone switch { 'B' => 0, 'H' => 1, 'G' => 2, _ => 3 };
            (state[0], state[1], state[2], state[3], state[4]) = (card.Tapped ? 1 : 0, card.Creature ? 1 : 0, card.Power / 4f, card.Toughness / 4f, card.Damage / 4f);
            (state[5], state[6], state[7], state[8], state[9], state[10]) = (card.Counters / 4f, card.Loyalty / 4f, card.New ? 1 : 0, card.FaceDown ? 1 : 0, card.Doors / 2f, attacking[n] ? 1 : 0);
            for (var i = 0; i < state.Length; i++)
                state[i] = Math.Clamp(state[i], -6, 6);
            var row = plain.Slice(n * width, width);
            _state1.Apply(state, middle);
            Gelu(middle);
            _state2.Apply(middle, row);
            Add(row, Of(_card, Name(card.Card)));
            Add(row, Of(_zone, zone * 2 + (card.Mine ? 1 : 0)));
        }
        _places.CopyTo(plain[(cards * width)..]);

        // The position: its numbers, the stack, the cards.
        var count = 1 + stack + cards;
        var rows = scratch.Take(count * width);
        var numbers = scratch.Take(_mean.Length);
        for (var i = 0; i < numbers.Length; i++)
            numbers[i] = Math.Clamp(((float)(i < input.Features.Count ? input.Features[i] : input.Rich[i - input.Features.Count]) - _mean[i]) / _std[i], -8, 8);
        var top = rows.Slice(0, width);
        _board.Apply(numbers, top);
        // (A step with nothing on the stack where no search is ever made, as a turn's beginning, where a rollout ends, is the unknown one: 12.)
        var searched = stack > 0 || input.Step is Step.Main1 or Step.BeginCombat or Step.DeclareAttackers or Step.DeclareBlockers or Step.Main2 or Step.End;
        Add(top, Of(_step, searched ? (int)input.Step * 3 + (input.Own ? 1 : 0) : 12 * 3 + 2));
        for (var n = 0; n < stack; n++)
        {
            var item = input.Stack[input.Stack.Count - stack + n];
            var row = rows.Slice((1 + n) * width, width);
            Of(_card, Name(item.Card)).CopyTo(row);
            Add(row, Of(_stacked, (item.Mine ? 2 : 0) + (item.Spell ? 1 : 0)));
            foreach (var target in item.Targets)
                _aimed.AddTo(Of(plain, Spot(target)), row);
        }
        for (var n = 0; n < cards; n++)
        {
            var row = rows.Slice((1 + stack + n) * width, width);
            Of(plain, n).CopyTo(row);
            if (input.Cards[n] is { Zone: 'B', On: >= 0 and var on })
                _host.AddTo(Of(plain, Spot(on)), row);
            if (blocks[n] >= 0)
                _blocked.AddTo(Of(plain, Spot(blocks[n])), row);
        }
        foreach (var layer in _body)
            Attend(layer, rows, [], scratch);
        for (var n = 0; n < count; n++)
            _after.Apply(rows.Slice(n * width, width));
        Span<float> answer = stackalloc float[1];
        _wins.Apply(rows.Slice(0, width), answer);
        var wins = answer[0];

        // The options, each built from what it does.
        var options = scratch.Take(input.Options.Count * width);
        if (input.Options.Count == 0)
            return (wins, []);
        // (Links point at the cards as the whole position made them, and at the three that aren't cards.)
        var linked = scratch.Take(plain.Length);
        plain.CopyTo(linked);
        rows[((1 + stack) * width)..].CopyTo(linked);
        var both = scratch.Take(2 * width);
        var paired = scratch.Take(width);
        // (What was said of a plan, in tenths of a chance against the mean of the plans it was said of.)
        var said = new float[_heard is null ? 0 : input.Options.Count * 3];
        for (var word = 0; word < 2 && said.Length > 0; word++)
        {
            var mean = input.Options.Where(x => x.Words is not null).Select(x => x.Words[word]).DefaultIfEmpty().Average();
            for (var n = 0; n < input.Options.Count; n++)
                if (input.Options[n].Words is { } words)
                    (said[3 * n + word], said[3 * n + 2]) = ((float)(words[word] - mean) * 10, 1);
        }
        Span<float> heard = stackalloc float[3];
        for (var n = 0; n < input.Options.Count; n++)
        {
            var option = input.Options[n];
            var row = options.Slice(n * width, width);
            var kind = option.Kind switch { "pass" => 0, "land" => 1, "cast" => 2, "activate" => 3, "unlock" => 4, _ => 5 };
            Of(_kind, kind).CopyTo(row);
            Add(row, Of(_card, Name(option.Card)));
            Add(row, Of(_ability, Small(option.Ability)));
            Add(row, Of(_mode, Small(option.Mode ?? -1)));
            Add(row, Of(_says, (option.Attack is null ? 0 : 2) + (option.Block is null ? 0 : 1)));
            if (option.Source >= 0)
                _source.AddTo(Of(linked, Spot(option.Source)), row);
            foreach (var target in option.Targets ?? [])
                _target.AddTo(Of(linked, Spot(target)), row);
            foreach (var attacker in option.Attack ?? [])
                _attacker.AddTo(Of(linked, Spot(attacker)), row);
            foreach (var pair in option.Block ?? [])
            {
                Of(linked, Spot(pair[0])).CopyTo(both);
                Of(linked, Spot(pair[1])).CopyTo(both[width..]);
                _pair.Apply(both, paired);
                Gelu(paired);
                Add(row, paired);
            }
            for (var i = 0; i < 3 && said.Length > 0; i++)
                heard[i] = Math.Clamp(said[3 * n + i], -6, 6);
            _heard?.AddTo(heard, row);
        }
        foreach (var layer in _across)
            Attend(layer, options, rows, scratch);
        var worth = new float[input.Options.Count];
        for (var n = 0; n < worth.Length; n++)
        {
            var row = options.Slice(n * width, width);
            _finish.Apply(row);
            _worth.Apply(row, worth.AsSpan(n, 1));
            _straight?.AddTo(said.AsSpan(3 * n, 2), worth.AsSpan(n, 1));
        }
        return (wins, worth);
    }

    static int Small(int x) => Math.Clamp(x, -1, 6) + 1;

    ReadOnlySpan<float> Of(ReadOnlySpan<float> table, int row) => table.Slice(row * _width, _width);

    /// <summary>
    /// The room an answer is worked out in, one a thread and used again: taken anew each time it would be memory gone cold, and
    /// reading that took longer than the sums.
    /// </summary>
    sealed class Scratch
    {
        [ThreadStatic] static Scratch _own;
        float[] _room = new float[1 << 18];
        int _used;

        public static Scratch Clean()
        {
            var own = _own ??= new();
            own._used = 0;
            return own;
        }

        public int Used { get => _used; set => _used = value; }

        /// <summary>So many numbers, of any value.</summary>
        public Span<float> Take(int count)
        {
            // (What was handed out before stays in the smaller array, which lives as long as it is used.)
            if (_used + count > _room.Length)
                (_room, _used) = (new float[Math.Max(2 * _room.Length, count)], 0);
            var taken = _room.AsSpan(_used, count);
            _used += count;
            return taken;
        }
    }

    /// <summary>One layer: each of the <paramref name="rows"/> looks at the <paramref name="others"/> (none: at the rows themselves), then thinks for itself.</summary>
    void Attend(Layer layer, Span<float> rows, ReadOnlySpan<float> others, Scratch scratch)
    {
        var before = scratch.Used;
        var width = _width;
        var part = width / Heads;
        var count = rows.Length / width;
        var normed = scratch.Take(rows.Length);
        rows.CopyTo(normed);
        for (var n = 0; n < count; n++)
            layer.Before.Apply(normed.Slice(n * width, width));
        if (others.IsEmpty)
            others = normed;
        var seen = others.Length / width;
        var query = scratch.Take(count * width);
        var both = scratch.Take(seen * width * 2);
        layer.Query.ApplyAll(normed, query, count);
        layer.KeyValue.ApplyAll(others, both, seen);
        // The keys and values of a head side by side, a row for each looked at, so that they are read in order.
        var gathered = scratch.Take(count * width);
        gathered.Clear();
        var weights = scratch.Take(seen);
        var own = scratch.Take(seen * part);
        var values = scratch.Take(seen * part);
        var scale = 1 / MathF.Sqrt(part);
        for (var head = 0; head < Heads; head++)
        {
            for (var m = 0; m < seen; m++)
            {
                both.Slice(m * width * 2 + head * part, part).CopyTo(own[(m * part)..]);
                both.Slice(m * width * 2 + width + head * part, part).CopyTo(values[(m * part)..]);
            }
            for (var n = 0; n < count; n++)
            {
                var asked = query.Slice(n * width + head * part, part);
                var most = float.NegativeInfinity;
                for (var m = 0; m < seen; m++)
                    most = Math.Max(most, weights[m] = scale * Dot(own.Slice(m * part, part), asked));
                for (var m = 0; m < seen; m++)
                    weights[m] -= most;
                Exp(weights);
                var sum = 0f;
                foreach (var w in weights)
                    sum += w;
                for (var m = 0; m < seen; m++)
                    weights[m] /= sum;
                Gather(values, weights, gathered.Slice(n * width + head * part, part));
            }
        }
        var joined = normed;
        layer.Join.ApplyAll(gathered, joined, count);
        Add(rows, joined);
        rows.CopyTo(joined);
        for (var n = 0; n < count; n++)
            layer.Between.Apply(joined.Slice(n * width, width));
        var thought = scratch.Take(count * layer.Up.Outputs);
        layer.Up.ApplyAll(joined, thought, count);
        Gelu(thought);
        layer.Down.ApplyAll(thought, joined, count);
        Add(rows, joined);
        scratch.Used = before;
    }

    /// <summary>The rows of a table, each as many times as its weight says, together: four rows at once.</summary>
    static void Gather(ReadOnlySpan<float> table, ReadOnlySpan<float> weights, Span<float> to)
    {
        var length = to.Length;
        var m = 0;
        for (; m <= weights.Length - 4; m += 4)
        {
            ReadOnlySpan<float> a = table.Slice(m * length, length), b = table.Slice((m + 1) * length, length), c = table.Slice((m + 2) * length, length), d = table.Slice((m + 3) * length, length);
            var i = 0;
            for (; i <= length - Vector<float>.Count; i += Vector<float>.Count)
                (new Vector<float>(to[i..]) + new Vector<float>(a[i..]) * weights[m] + new Vector<float>(b[i..]) * weights[m + 1] + new Vector<float>(c[i..]) * weights[m + 2] + new Vector<float>(d[i..]) * weights[m + 3]).CopyTo(to[i..]);
            for (; i < length; i++)
                to[i] += a[i] * weights[m] + b[i] * weights[m + 1] + c[i] * weights[m + 2] + d[i] * weights[m + 3];
        }
        for (; m < weights.Length; m++)
            Add(to, table.Slice(m * length, length), weights[m]);
    }

    /// <summary>
    /// A matrix, and what is added to each output. Kept in panels of as many outputs as fill four vectors, all of a panel's
    /// weights of one input side by side: an input is then spread over the panel's outputs, and nothing summed across a vector.
    /// </summary>
    sealed class Dense
    {
        static readonly int _panel = 4 * Vector<float>.Count;

        readonly float[] _weights, _bias;
        readonly int _inputs;

        public int Outputs { get; }

        public Dense(float[] weights, float[] bias, int width)
        {
            (_bias, Outputs) = (bias, bias?.Length ?? width);
            _inputs = weights.Length / Outputs;
            _weights = new float[(Outputs + _panel - 1) / _panel * _panel * _inputs];
            for (var i = 0; i < Outputs; i++)
                for (var j = 0; j < _inputs; j++)
                    _weights[(i / _panel * _inputs + j) * _panel + i % _panel] = weights[i * _inputs + j];
        }

        public void Apply(ReadOnlySpan<float> input, Span<float> output)
        {
            output[..Outputs].Clear();
            AddTo(input, output);
        }

        public void AddTo(ReadOnlySpan<float> input, Span<float> output)
        {
            for (var at = 0; at < Outputs; at += _panel)
                One(at, input, output);
            if (_bias is not null)
                Add(output, _bias);
        }

        /// <summary>For the first <paramref name="count"/> rows of the input, two at a time; the output is overwritten.</summary>
        public void ApplyAll(ReadOnlySpan<float> input, Span<float> output, int count)
        {
            output[..(count * Outputs)].Clear();
            for (var at = 0; at < Outputs; at += _panel)
            {
                var n = 0;
                if (at + _panel <= Outputs)
                    for (; n < count - 1; n += 2)
                        Two(at, input.Slice(n * _inputs, 2 * _inputs), output.Slice(n * Outputs, 2 * Outputs));
                for (; n < count; n++)
                    One(at, input.Slice(n * _inputs, _inputs), output.Slice(n * Outputs, Outputs));
            }
            if (_bias is not null)
                for (var n = 0; n < count; n++)
                    Add(output.Slice(n * Outputs, Outputs), _bias);
        }

        void One(int at, ReadOnlySpan<float> input, Span<float> output)
        {
            nint lanes = Vector<float>.Count;
            ref var w = ref _weights.AsSpan(at * _inputs, _panel * _inputs)[0];
            Vector<float> a = default, b = default, c = default, d = default;
            for (var j = 0; j < _inputs; j++, w = ref Unsafe.Add(ref w, 4 * lanes))
            {
                var x = new Vector<float>(input[j]);
                a = Plus(a, x, At(ref w, 0));
                b = Plus(b, x, At(ref w, lanes));
                c = Plus(c, x, At(ref w, 2 * lanes));
                d = Plus(d, x, At(ref w, 3 * lanes));
            }
            // (The last panel may hold fewer outputs than it has room for.)
            var left = Math.Min(_panel, Outputs - at);
            Span<float> whole = left < _panel ? stackalloc float[_panel] : output.Slice(at, _panel);
            if (left < _panel)
                whole.Clear();
            ref var to = ref whole[0];
            Put(ref to, a);
            Put(ref Unsafe.Add(ref to, lanes), b);
            Put(ref Unsafe.Add(ref to, 2 * lanes), c);
            Put(ref Unsafe.Add(ref to, 3 * lanes), d);
            for (var i = 0; left < _panel && i < left; i++)
                output[at + i] += whole[i];
        }

        void Two(int at, ReadOnlySpan<float> input, Span<float> output)
        {
            nint lanes = Vector<float>.Count;
            ref var w = ref _weights.AsSpan(at * _inputs, _panel * _inputs)[0];
            ref var first = ref MemoryMarshal.GetReference(input[..(2 * _inputs)]);
            ref var second = ref Unsafe.Add(ref first, _inputs);
            Vector<float> a = default, b = default, c = default, d = default, e = default, f = default, g = default, h = default;
            for (nint j = 0; j < _inputs; j++, w = ref Unsafe.Add(ref w, 4 * lanes))
            {
                var (x, y) = (new Vector<float>(Unsafe.Add(ref first, j)), new Vector<float>(Unsafe.Add(ref second, j)));
                var one = At(ref w, 0);
                a = Plus(a, x, one);
                e = Plus(e, y, one);
                var two = At(ref w, lanes);
                b = Plus(b, x, two);
                f = Plus(f, y, two);
                var three = At(ref w, 2 * lanes);
                c = Plus(c, x, three);
                g = Plus(g, y, three);
                var four = At(ref w, 3 * lanes);
                d = Plus(d, x, four);
                h = Plus(h, y, four);
            }
            ref var to = ref output.Slice(at, _panel)[0];
            Put(ref to, a);
            Put(ref Unsafe.Add(ref to, lanes), b);
            Put(ref Unsafe.Add(ref to, 2 * lanes), c);
            Put(ref Unsafe.Add(ref to, 3 * lanes), d);
            to = ref output.Slice(Outputs + at, _panel)[0];
            Put(ref to, e);
            Put(ref Unsafe.Add(ref to, lanes), f);
            Put(ref Unsafe.Add(ref to, 2 * lanes), g);
            Put(ref Unsafe.Add(ref to, 3 * lanes), h);
        }

        /// <summary>Adds a vector to what is there. (The sums mustn't be handed to a method as they are: they would be kept in memory all through the loop, not in the processor.)</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static void Put(ref float output, Vector<float> x) =>
            Unsafe.WriteUnaligned(ref Unsafe.As<float, byte>(ref output), At(ref output, 0) + x);

        /// <summary>sum + x * y, in one step where the processor has it.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static Vector<float> Plus(Vector<float> sum, Vector<float> x, Vector<float> y) =>
            Fma.IsSupported && Vector<float>.Count == Vector256<float>.Count ? Fma.MultiplyAdd(x.AsVector256(), y.AsVector256(), sum.AsVector256()).AsVector() : sum + x * y;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static Vector<float> At(ref float x, nint i) => Unsafe.ReadUnaligned<Vector<float>>(ref Unsafe.As<float, byte>(ref Unsafe.Add(ref x, i)));
    }

    sealed class Norm(float[] weights, float[] bias)
    {
        public void Apply(Span<float> row)
        {
            var lanes = MemoryMarshal.Cast<float, Vector<float>>(row);
            var rest = lanes.Length * Vector<float>.Count;
            var sum = Vector<float>.Zero;
            foreach (var x in lanes)
                sum += x;
            var mean = Vector.Sum(sum);
            for (var i = rest; i < row.Length; i++)
                mean += row[i];
            mean /= row.Length;
            var spreads = Vector<float>.Zero;
            foreach (var x in lanes)
                spreads += (x - new Vector<float>(mean)) * (x - new Vector<float>(mean));
            var spread = Vector.Sum(spreads);
            for (var i = rest; i < row.Length; i++)
                spread += (row[i] - mean) * (row[i] - mean);
            var scale = 1 / MathF.Sqrt(spread / row.Length + 1e-5f);
            ReadOnlySpan<Vector<float>> w = MemoryMarshal.Cast<float, Vector<float>>(weights), b = MemoryMarshal.Cast<float, Vector<float>>(bias);
            for (var i = 0; i < lanes.Length; i++)
                lanes[i] = (lanes[i] - new Vector<float>(mean)) * scale * w[i] + b[i];
            for (var i = rest; i < row.Length; i++)
                row[i] = (row[i] - mean) * scale * weights[i] + bias[i];
        }
    }

    static float Dot(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        var (sum, i) = (Vector<float>.Zero, 0);
        for (; i <= a.Length - Vector<float>.Count; i += Vector<float>.Count)
            sum += new Vector<float>(a[i..]) * new Vector<float>(b[i..]);
        var total = Vector.Sum(sum);
        for (; i < a.Length; i++)
            total += a[i] * b[i];
        return total;
    }

    static void Add(Span<float> to, ReadOnlySpan<float> what, float times = 1)
    {
        var i = 0;
        for (; i <= to.Length - Vector<float>.Count; i += Vector<float>.Count)
            (new Vector<float>(to[i..]) + new Vector<float>(what[i..]) * times).CopyTo(to[i..]);
        for (; i < to.Length; i++)
            to[i] += what[i] * times;
    }

    /// <summary>e to the x, for x at most 0: a power of two, and a series for what is left of it.</summary>
    static Vector<float> Exp(Vector<float> x)
    {
        x = Vector.Max(x, new Vector<float>(-87));
        var whole = Vector.Floor(x * new Vector<float>(1.44269504f) + new Vector<float>(0.5f));
        x = x - whole * new Vector<float>(0.693359375f) + whole * new Vector<float>(2.12194440e-4f);
        var y = new Vector<float>(1.9875691500e-4f);
        y = y * x + new Vector<float>(1.3981999507e-3f);
        y = y * x + new Vector<float>(8.3334519073e-3f);
        y = y * x + new Vector<float>(4.1665795894e-2f);
        y = y * x + new Vector<float>(1.6666665459e-1f);
        y = y * x + new Vector<float>(5.0000001201e-1f);
        y = y * x * x + x + Vector<float>.One;
        return y * Vector.AsVectorSingle(Vector.ShiftLeft(Vector.ConvertToInt32(whole) + new Vector<int>(127), 23));
    }

    static void Exp(Span<float> row)
    {
        var i = 0;
        for (; i <= row.Length - Vector<float>.Count; i += Vector<float>.Count)
            Exp(new Vector<float>(row[i..])).CopyTo(row[i..]);
        for (; i < row.Length; i++)
            row[i] = MathF.Exp(row[i]);
    }

    /// <summary>x times the chance that a normal variable is under x (the error function to within 2e-7: Abramowitz and Stegun 7.1.26).</summary>
    static void Gelu(Span<float> row)
    {
        var i = 0;
        for (; i <= row.Length - Vector<float>.Count; i += Vector<float>.Count)
        {
            var x = new Vector<float>(row[i..]);
            var z = Vector.Abs(x) * new Vector<float>(0.70710678f);
            var t = Vector<float>.One / (Vector<float>.One + new Vector<float>(0.3275911f) * z);
            var tail = new Vector<float>(1.061405429f) * t - new Vector<float>(1.453152027f);
            tail = tail * t + new Vector<float>(1.421413741f);
            tail = tail * t - new Vector<float>(0.284496736f);
            tail = (tail * t + new Vector<float>(0.254829592f)) * t * Exp(-z * z) * new Vector<float>(0.5f);
            (x * Vector.ConditionalSelect(Vector.GreaterThanOrEqual(x, Vector<float>.Zero), Vector<float>.One - tail, tail)).CopyTo(row[i..]);
        }
        for (; i < row.Length; i++)
        {
            var z = Math.Abs(row[i]) * 0.70710678f;
            var t = 1 / (1 + 0.3275911f * z);
            var tail = ((((1.061405429f * t - 1.453152027f) * t + 1.421413741f) * t - 0.284496736f) * t + 0.254829592f) * t * MathF.Exp(-z * z);
            row[i] *= row[i] >= 0 ? 1 - 0.5f * tail : 0.5f * tail;
        }
    }
}
