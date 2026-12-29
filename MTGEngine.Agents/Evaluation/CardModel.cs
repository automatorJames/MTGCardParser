using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;

namespace MTGEngine.Agents.Evaluation;

/// <summary>
/// A learned judge that reads the cards in a position (<see cref="PositionCards"/>) beside the summary numbers: each card is
/// a learned vector, its state is added, and a few layers of attention over the whole set give one number, the log-odds that
/// the player wins. Trained by <c>tools/model/train.py</c> (its <c>CardSet</c>), written by <c>export.py</c>; here only
/// carried out, in plain C# so it runs wherever the engine does.
/// </summary>
public sealed class CardModel
{
    const int Heads = 4, MostCards = 96;

    /// <summary>What <c>export.py</c> writes at the start of the file.</summary>
    const string Kind = "\"cardmodel\"";

    readonly Dictionary<string, int> _cards;
    readonly float[] _mean, _std;
    readonly int _width;
    readonly float[] _cardVectors, _zoneVectors;
    readonly Dense _state1, _state2, _board, _out;
    readonly Norm _outNorm;
    readonly Layer[] _layers;

    public IReadOnlyList<string> Features { get; }

    sealed record File(string Kind, int Width, string[] Cards, string[] Features, Dictionary<string, string> Tensors);

    sealed record Layer(Norm Before, Dense QueryKeyValue, Dense Join, Norm Between, Dense Up, Dense Down);

    /// <summary>Whether it has seen the card in training.</summary>
    public bool Knows(string card) => _cards.ContainsKey(card);

    public static bool IsModel(string json) => json.AsSpan(0, Math.Min(json.Length, 200)).Contains(Kind, StringComparison.Ordinal);

    public static CardModel FromJson(string json) =>
        new(JsonSerializer.Deserialize<File>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? throw new FormatException("no model"));

    CardModel(File file)
    {
        float[] Read(string name)
        {
            var bytes = Convert.FromBase64String(file.Tensors.TryGetValue(name, out var text) ? text : throw new FormatException($"the model has no {name}"));
            var values = new float[bytes.Length / 4];
            for (var i = 0; i < values.Length; i++)
                values[i] = BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(4 * i));
            return values;
        }
        Dense Dense(string name, string bias = null) => new(Read(bias is null ? name + ".weight" : name), Read(bias ?? name + ".bias"));
        Norm Norm(string name) => new(Read(name + ".weight"), Read(name + ".bias"));

        Features = file.Features;
        _width = file.Width;
        // (0 is no card; one the model never saw has no vector of its own, only its state.)
        _cards = file.Cards.Select((x, i) => (x, i)).Where(x => x.i > 0).ToDictionary(x => x.x, x => x.i);
        (_mean, _std) = (Read("mean"), Read("std"));
        (_cardVectors, _zoneVectors) = (Read("card.weight"), Read("zone.weight"));
        (_state1, _state2, _board) = (Dense("state.0"), Dense("state.2"), Dense("board"));
        (_outNorm, _out) = (Norm("out.0"), Dense("out.1"));
        var layers = 0;
        while (file.Tensors.ContainsKey($"body.layers.{layers}.norm1.weight"))
            layers++;
        _layers = [.. Enumerable.Range(0, layers).Select(i => $"body.layers.{i}.").Select(at => new Layer(Norm(at + "norm1"),
            Dense(at + "self_attn.in_proj_weight", at + "self_attn.in_proj_bias"), Dense(at + "self_attn.out_proj"),
            Norm(at + "norm2"), Dense(at + "linear1"), Dense(at + "linear2")))];
        if (_mean.Length != Features.Count || _cardVectors.Length != file.Cards.Length * _width || layers == 0)
            throw new FormatException("the model's parts don't fit together");
    }

    /// <summary>The log-odds that the player wins, from the summary <paramref name="numbers"/> and the <paramref name="cards"/> as they see them.</summary>
    public double Logit(IReadOnlyList<double> numbers, IReadOnlyList<PositionCards.Entry> cards)
    {
        var width = _width;
        var count = 1 + Math.Min(cards.Count, MostCards);
        // The first row stands for the position; the others for a card each.
        var rows = new float[count * width];
        Span<float> Row(int i) => rows.AsSpan(i * width, width);

        var board = new float[numbers.Count];
        for (var i = 0; i < board.Length; i++)
            board[i] = Math.Clamp(((float)numbers[i] - _mean[i]) / _std[i], -8, 8);
        _board.Apply(board, Row(0));

        Span<float> state = stackalloc float[10];
        var (between, added) = (new float[_state1.Outputs], new float[width]);
        for (var n = 1; n < count; n++)
        {
            var card = cards[n - 1];
            var zone = card.Zone switch { 'B' => 0, 'H' => 1, 'G' => 2, _ => 3 };
            (state[0], state[1], state[2], state[3], state[4]) = (card.Tapped ? 1 : 0, card.Creature ? 1 : 0, card.Power / 4f, card.Toughness / 4f, card.Damage / 4f);
            (state[5], state[6], state[7], state[8], state[9]) = (card.Counters / 4f, card.Loyalty / 4f, card.New ? 1 : 0, card.FaceDown ? 1 : 0, card.Doors / 2f);
            for (var i = 0; i < state.Length; i++)
                state[i] = Math.Clamp(state[i], -6, 6);
            _state1.Apply(state, between);
            Gelu(between);
            _state2.Apply(between, added);
            var row = Row(n);
            var which = _cards.GetValueOrDefault(card.Card);
            Add(row, _cardVectors.AsSpan(which * width, width), which == 0 ? 0 : 1);
            Add(row, _zoneVectors.AsSpan((zone * 2 + (card.Mine ? 1 : 0)) * width, width), 1);
            Add(row, added, 1);
        }

        for (var i = 0; i < _layers.Length; i++)
            Attend(_layers[i], rows, count, last: i == _layers.Length - 1);
        _outNorm.Apply(Row(0));
        Span<float> answer = stackalloc float[1];
        _out.Apply(Row(0), answer);
        return answer[0];
    }

    /// <summary>One layer: every row looks at all of them, then thinks for itself. Of the <paramref name="last"/> only the first row is read, so only it is worked out.</summary>
    void Attend(Layer layer, float[] rows, int count, bool last)
    {
        var width = _width;
        var part = width / Heads;
        var (each, normed, joined, thought) = (new float[count * width * 3], new float[width], new float[width], new float[layer.Up.Outputs]);
        for (var n = 0; n < count; n++)
        {
            rows.AsSpan(n * width, width).CopyTo(normed);
            layer.Before.Apply(normed);
            layer.QueryKeyValue.Apply(normed, each.AsSpan(n * width * 3, width * 3));
        }
        var weights = new float[count];
        var scale = 1 / MathF.Sqrt(part);
        for (var n = 0; n < (last ? 1 : count); n++)
        {
            Array.Clear(joined);
            for (var head = 0; head < Heads; head++)
            {
                var query = each.AsSpan(n * width * 3 + head * part, part);
                var most = float.NegativeInfinity;
                for (var m = 0; m < count; m++)
                    most = Math.Max(most, weights[m] = scale * Dot(query, each.AsSpan(m * width * 3 + width + head * part, part)));
                var sum = 0f;
                for (var m = 0; m < count; m++)
                    sum += weights[m] = MathF.Exp(weights[m] - most);
                var gathered = joined.AsSpan(head * part, part);
                for (var m = 0; m < count; m++)
                    Add(gathered, each.AsSpan(m * width * 3 + 2 * width + head * part, part), weights[m] / sum);
            }
            var row = rows.AsSpan(n * width, width);
            layer.Join.Apply(joined, normed);
            Add(row, normed, 1);
            row.CopyTo(normed);
            layer.Between.Apply(normed);
            layer.Up.Apply(normed, thought);
            Gelu(thought);
            layer.Down.Apply(thought, normed);
            Add(row, normed, 1);
        }
    }

    /// <summary>A matrix, a row for each output, and what is added to each.</summary>
    sealed class Dense(float[] weights, float[] bias)
    {
        public int Outputs => bias.Length;

        public void Apply(ReadOnlySpan<float> input, Span<float> output)
        {
            for (var i = 0; i < bias.Length; i++)
                output[i] = bias[i] + Dot(weights.AsSpan(i * input.Length, input.Length), input);
        }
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

    static void Add(Span<float> to, ReadOnlySpan<float> what, float times)
    {
        var i = 0;
        for (; i <= to.Length - Vector<float>.Count; i += Vector<float>.Count)
            (new Vector<float>(to[i..]) + new Vector<float>(what[i..]) * times).CopyTo(to[i..]);
        for (; i < to.Length; i++)
            to[i] += what[i] * times;
    }

    /// <summary>x times the chance that a normal variable is under x.</summary>
    static void Gelu(Span<float> row)
    {
        for (var i = 0; i < row.Length; i++)
        {
            // The error function to within 2e-7 (Abramowitz and Stegun 7.1.26).
            var z = Math.Abs(row[i]) * 0.70710678f;
            var t = 1 / (1 + 0.3275911f * z);
            var tail = ((((1.061405429f * t - 1.453152027f) * t + 1.421413741f) * t - 0.284496736f) * t + 0.254829592f) * t * MathF.Exp(-z * z);
            row[i] *= row[i] >= 0 ? 1 - 0.5f * tail : 0.5f * tail;
        }
    }
}
