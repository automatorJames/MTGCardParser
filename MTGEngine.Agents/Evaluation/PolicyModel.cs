using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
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
    readonly Layer[] _body, _across;

    public IReadOnlyList<string> Features { get; }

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
        var plain = new float[(cards + 3) * width];
        Span<float> state = stackalloc float[11];
        var between = new float[Math.Max(_state1.Outputs, 2 * width)];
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
            var row = plain.AsSpan(n * width, width);
            var middle = between.AsSpan(0, _state1.Outputs);
            _state1.Apply(state, middle);
            Gelu(middle);
            _state2.Apply(middle, row);
            Add(row, Of(_card, Name(card.Card)));
            Add(row, Of(_zone, zone * 2 + (card.Mine ? 1 : 0)));
        }
        _places.CopyTo(plain, cards * width);

        // The position: its numbers, the stack, the cards.
        var count = 1 + stack + cards;
        var rows = new float[count * width];
        var numbers = new float[_mean.Length];
        for (var i = 0; i < numbers.Length; i++)
            numbers[i] = Math.Clamp(((float)(i < input.Features.Count ? input.Features[i] : input.Rich[i - input.Features.Count]) - _mean[i]) / _std[i], -8, 8);
        var top = rows.AsSpan(0, width);
        _board.Apply(numbers, top);
        Add(top, Of(_step, (int)input.Step * 3 + (input.Own ? 1 : 0)));
        for (var n = 0; n < stack; n++)
        {
            var item = input.Stack[input.Stack.Count - stack + n];
            var row = rows.AsSpan((1 + n) * width, width);
            Of(_card, Name(item.Card)).CopyTo(row);
            Add(row, Of(_stacked, (item.Mine ? 2 : 0) + (item.Spell ? 1 : 0)));
            foreach (var target in item.Targets)
                _aimed.AddTo(Of(plain, Spot(target)), row);
        }
        for (var n = 0; n < cards; n++)
        {
            var row = rows.AsSpan((1 + stack + n) * width, width);
            Of(plain, n).CopyTo(row);
            if (input.Cards[n] is { Zone: 'B', On: >= 0 and var on })
                _host.AddTo(Of(plain, Spot(on)), row);
            if (blocks[n] >= 0)
                _blocked.AddTo(Of(plain, Spot(blocks[n])), row);
        }
        foreach (var layer in _body)
        {
            var normed = (float[])rows.Clone();
            for (var n = 0; n < count; n++)
                layer.Before.Apply(normed.AsSpan(n * width, width));
            Attend(layer, rows, count, normed, normed, count);
        }
        for (var n = 0; n < count; n++)
            _after.Apply(rows.AsSpan(n * width, width));
        Span<float> answer = stackalloc float[1];
        _wins.Apply(rows.AsSpan(0, width), answer);
        var wins = answer[0];

        // The options, each built from what it does.
        var options = new float[input.Options.Count * width];
        if (input.Options.Count == 0)
            return (wins, []);
        ReadOnlySpan<float> Linked(int place) => Spot(place) is var spot && spot < cards ? rows.AsSpan((1 + stack + spot) * width, width) : Of(plain, spot);
        var both = new float[2 * width];
        var paired = new float[width];
        for (var n = 0; n < input.Options.Count; n++)
        {
            var option = input.Options[n];
            var row = options.AsSpan(n * width, width);
            var kind = option.Kind switch { "pass" => 0, "land" => 1, "cast" => 2, "activate" => 3, "unlock" => 4, _ => 5 };
            Of(_kind, kind).CopyTo(row);
            Add(row, Of(_card, Name(option.Card)));
            Add(row, Of(_ability, Small(option.Ability)));
            Add(row, Of(_mode, Small(option.Mode ?? -1)));
            Add(row, Of(_says, (option.Attack is null ? 0 : 2) + (option.Block is null ? 0 : 1)));
            if (option.Source >= 0)
                _source.AddTo(Linked(option.Source), row);
            foreach (var target in option.Targets ?? [])
                _target.AddTo(Linked(target), row);
            foreach (var attacker in option.Attack ?? [])
                _attacker.AddTo(Linked(attacker), row);
            foreach (var pair in option.Block ?? [])
            {
                Linked(pair[0]).CopyTo(both);
                Linked(pair[1]).CopyTo(both.AsSpan(width));
                _pair.Apply(both, paired);
                Gelu(paired);
                Add(row, paired);
            }
        }
        foreach (var layer in _across)
        {
            var normed = (float[])options.Clone();
            for (var n = 0; n < input.Options.Count; n++)
                layer.Before.Apply(normed.AsSpan(n * width, width));
            Attend(layer, options, input.Options.Count, normed, rows, count);
        }
        var worth = new float[input.Options.Count];
        for (var n = 0; n < worth.Length; n++)
        {
            var row = options.AsSpan(n * width, width);
            _finish.Apply(row);
            _worth.Apply(row, worth.AsSpan(n, 1));
        }
        return (wins, worth);
    }

    static int Small(int x) => Math.Clamp(x, -1, 6) + 1;

    ReadOnlySpan<float> Of(float[] table, int row) => table.AsSpan(row * _width, _width);

    /// <summary>One layer: each of the <paramref name="rows"/> looks at the <paramref name="others"/>, then thinks for itself.</summary>
    void Attend(Layer layer, float[] rows, int count, float[] normed, float[] others, int seen)
    {
        var width = _width;
        var part = width / Heads;
        var (queries, keys) = (new float[count * width], new float[seen * width * 2]);
        layer.Query.ApplyAll(normed, queries, count);
        layer.KeyValue.ApplyAll(others, keys, seen);
        var gathered = new float[count * width];
        var weights = new float[seen];
        var scale = 1 / MathF.Sqrt(part);
        for (var n = 0; n < count; n++)
            for (var head = 0; head < Heads; head++)
            {
                var query = queries.AsSpan(n * width + head * part, part);
                var most = float.NegativeInfinity;
                for (var m = 0; m < seen; m++)
                    most = Math.Max(most, weights[m] = scale * Dot(query, keys.AsSpan(m * width * 2 + head * part, part)));
                for (var m = 0; m < seen; m++)
                    weights[m] -= most;
                Exp(weights);
                var sum = 0f;
                foreach (var w in weights)
                    sum += w;
                var to = gathered.AsSpan(n * width + head * part, part);
                for (var m = 0; m < seen; m++)
                    Add(to, keys.AsSpan(m * width * 2 + width + head * part, part), weights[m] / sum);
            }
        var joined = queries;
        layer.Join.ApplyAll(gathered, joined, count);
        Add(rows, joined);
        rows.CopyTo(joined.AsSpan());
        for (var n = 0; n < count; n++)
            layer.Between.Apply(joined.AsSpan(n * width, width));
        var thought = new float[count * layer.Up.Outputs];
        layer.Up.ApplyAll(joined, thought, count);
        Gelu(thought);
        layer.Down.ApplyAll(thought, joined, count);
        Add(rows, joined);
    }

    /// <summary>A matrix, a row for each output, and what is added to each.</summary>
    sealed class Dense(float[] weights, float[] bias, int width)
    {
        public int Outputs => bias?.Length ?? width;

        public void Apply(ReadOnlySpan<float> input, Span<float> output)
        {
            Multiply(input, output, add: false);
            if (bias is not null)
                Add(output, bias);
        }

        public void AddTo(ReadOnlySpan<float> input, Span<float> output)
        {
            Multiply(input, output, add: true);
            if (bias is not null)
                Add(output, bias);
        }

        public void ApplyAll(float[] input, float[] output, int count)
        {
            var (from, to) = (weights.Length / Outputs, Outputs);
            for (var n = 0; n < count; n++)
                Apply(input.AsSpan(n * from, from), output.AsSpan(n * to, to));
        }

        /// <summary>Four outputs at once, two vectors of each: as much as a core does side by side.</summary>
        void Multiply(ReadOnlySpan<float> input, Span<float> output, bool add)
        {
            var (length, outputs, lanes) = (input.Length, Outputs, Vector<float>.Count);
            ref var x = ref MemoryMarshal.GetReference(input);
            var i = 0;
            for (; i <= outputs - 4; i += 4)
            {
                ref var a = ref weights[i * length];
                ref var b = ref Unsafe.Add(ref a, length);
                ref var c = ref Unsafe.Add(ref b, length);
                ref var d = ref Unsafe.Add(ref c, length);
                Vector<float> a1 = default, b1 = default, c1 = default, d1 = default, a2 = default, b2 = default, c2 = default, d2 = default;
                var j = 0;
                for (; j <= length - 2 * lanes; j += 2 * lanes)
                {
                    var first = At(ref x, j);
                    var second = At(ref x, j + lanes);
                    a1 += first * At(ref a, j);
                    b1 += first * At(ref b, j);
                    c1 += first * At(ref c, j);
                    d1 += first * At(ref d, j);
                    a2 += second * At(ref a, j + lanes);
                    b2 += second * At(ref b, j + lanes);
                    c2 += second * At(ref c, j + lanes);
                    d2 += second * At(ref d, j + lanes);
                }
                var (p, q, r, s) = (Vector.Sum(a1 + a2), Vector.Sum(b1 + b2), Vector.Sum(c1 + c2), Vector.Sum(d1 + d2));
                for (; j < length; j++)
                {
                    var v = Unsafe.Add(ref x, j);
                    p += v * Unsafe.Add(ref a, j);
                    q += v * Unsafe.Add(ref b, j);
                    r += v * Unsafe.Add(ref c, j);
                    s += v * Unsafe.Add(ref d, j);
                }
                if (add)
                    (p, q, r, s) = (p + output[i], q + output[i + 1], r + output[i + 2], s + output[i + 3]);
                (output[i], output[i + 1], output[i + 2], output[i + 3]) = (p, q, r, s);
            }
            for (; i < outputs; i++)
                output[i] = (add ? output[i] : 0) + Dot(weights.AsSpan(i * length, length), input);
        }

        static Vector<float> At(ref float x, int i) => Unsafe.ReadUnaligned<Vector<float>>(ref Unsafe.As<float, byte>(ref Unsafe.Add(ref x, i)));
    }

    sealed class Norm(float[] weights, float[] bias)
    {
        public void Apply(Span<float> row)
        {
            var mean = 0f;
            foreach (var x in row)
                mean += x;
            mean /= row.Length;
            var spread = 0f;
            foreach (var x in row)
                spread += (x - mean) * (x - mean);
            var scale = 1 / MathF.Sqrt(spread / row.Length + 1e-5f);
            for (var i = 0; i < row.Length; i++)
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
