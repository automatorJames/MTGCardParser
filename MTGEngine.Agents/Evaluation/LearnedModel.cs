using System.Text.Json;

namespace MTGEngine.Agents.Evaluation;

/// <summary>
/// A learned evaluation (ConsoleUtility's <c>evaltrain … out=</c>): logistic regression or a network with one tanh hidden
/// layer over the standard terms' features (<see cref="BoardEvaluator.Features"/>) and <see cref="PositionFeatures"/>,
/// standardized as in training. <see cref="Logit"/> is the log-odds that the player wins.
/// </summary>
public sealed class LearnedModel
{
    public IReadOnlyList<string> Names { get; }
    readonly double[] _mean, _scale, _output;
    readonly double[][] _hidden;

    LearnedModel(IReadOnlyList<string> names, double[] mean, double[] scale, double[][] hidden, double[] output) =>
        (Names, _mean, _scale, _hidden, _output) = (names, mean, scale, hidden, output);

    sealed record File(string[] Names, double[] Mean, double[] Scale, double[][] Hidden, double[] Output);

    /// <summary>Whether the JSON is a model rather than a weights file.</summary>
    public static bool IsModel(string json) => json.Contains("\"output\"", StringComparison.Ordinal);

    public static LearnedModel FromJson(string json)
    {
        var file = JsonSerializer.Deserialize<File>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? throw new FormatException("no model");
        if (file.Mean.Length != file.Names.Length || file.Scale.Length != file.Names.Length)
            throw new FormatException("the model's scaling doesn't match its features");
        return new(file.Names, file.Mean, file.Scale, file.Hidden ?? [], file.Output);
    }

    public double Logit(double[] input)
    {
        var x = new double[input.Length];
        for (var i = 0; i < x.Length; i++)
            x[i] = (input[i] - _mean[i]) / _scale[i];
        if (_hidden.Length == 0)
            return Dot(_output, x);
        var layer = new double[_hidden.Length];
        for (var h = 0; h < layer.Length; h++)
            layer[h] = Math.Tanh(Dot(_hidden[h], x));
        return Dot(_output, layer);
    }

    /// <summary>Weights then the bias last.</summary>
    static double Dot(double[] weights, double[] x)
    {
        var sum = weights[^1];
        for (var i = 0; i < x.Length; i++)
            sum += weights[i] * x[i];
        return sum;
    }
}
