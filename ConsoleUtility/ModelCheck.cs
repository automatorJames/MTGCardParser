using System.Diagnostics;
using System.Text.Json.Nodes;
using MTGEngine.Agents.Evaluation;

namespace ConsoleUtility;

/// <summary>Holds the engine's answers of a card-reading judge (<see cref="CardModel"/>) against those it gave where it was trained, on positions saved by <c>evalcheck … dump= cards=1</c>.</summary>
static class ModelCheck
{
    public static void Run(string modelPath, string positionsPath)
    {
        var json = File.ReadAllText(modelPath);
        var model = CardModel.FromJson(json);
        var examples = JsonNode.Parse(json)!["examples"]!.AsArray().Select(x => x!.AsArray())
            .ToDictionary(x => (x[0]!.GetValue<int>(), x[1]!.GetValue<int>(), x[2]!.GetValue<int>()), x => x[3]!.GetValue<double>());
        var positions = new List<(double[] Numbers, List<PositionCards.Entry> Cards, double Expected)>();
        foreach (var line in File.ReadLines(positionsPath).Skip(1))
        {
            var x = JsonNode.Parse(line)!;
            if (!examples.Remove((x["game"]!.GetValue<int>(), x["turn"]!.GetValue<int>(), x["player"]!.GetValue<int>()), out var expected))
                continue;
            positions.Add(([.. x["features"]!.AsArray().Concat(x["rich"]!.AsArray()).Select(v => v!.GetValue<double>())], [.. x["cards"]!.AsArray().Select(c => Entry(c!.AsArray()))], expected));
            if (examples.Count == 0)
                break;
        }
        var worst = positions.Max(x => Math.Abs(model.Logit(x.Numbers, x.Cards) - x.Expected));
        var clock = Stopwatch.StartNew();
        const int Times = 5;
        for (var i = 0; i < Times; i++)
            foreach (var x in positions)
                model.Logit(x.Numbers, x.Cards);
        Console.WriteLine($"{positions.Count} positions, {positions.Average(x => x.Cards.Count):F0} cards each: the largest difference is {worst:F5} (log-odds); {clock.Elapsed.TotalMilliseconds / Times / positions.Count:F2} ms an answer");
    }

    public static void Policy(string modelPath, string examplesPath)
    {
        var model = PolicyModel.Load(modelPath);
        var (worst, inputs) = (0.0, new List<PolicyInput>());
        foreach (var line in File.ReadLines(examplesPath))
        {
            var x = JsonNode.Parse(line)!;
            inputs.Add(PolicyInput.FromJson(line));
            var (wins, worth) = model.Raw(inputs[^1]);
            worst = Math.Max(worst, Math.Abs(wins - x["wins"]!.GetValue<double>()));
            foreach (var (mine, theirs) in worth.Zip(x["worth"]!.AsArray()))
                worst = Math.Max(worst, Math.Abs(mine - theirs!.GetValue<double>()));
        }
        // (Asked until the runtime has settled on its fastest code, then timed.)
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed.TotalSeconds < 3)
            foreach (var x in inputs)
                model.Evaluate(x);
        clock.Restart();
        var asked = 0;
        for (; clock.Elapsed.TotalSeconds < 3; asked += inputs.Count)
            foreach (var x in inputs)
                model.Evaluate(x);
        var decision = clock.Elapsed.TotalMilliseconds / asked;
        var bare = inputs.Select(x => x with { Options = [] }).ToList();
        clock.Restart();
        for (asked = 0; clock.Elapsed.TotalSeconds < 3; asked += bare.Count)
            foreach (var x in bare)
                model.Evaluate(x);
        Console.WriteLine($"{inputs.Count} decisions, {inputs.Average(x => x.Cards.Count):F0} cards and {inputs.Average(x => x.Options.Count):F1} options each: the largest difference is {worst:F6} (log-odds); {decision:F3} ms a decision on one core, {clock.Elapsed.TotalMilliseconds / asked:F3} ms a position with no options");
    }

    /// <summary>A card as evalcheck saves it.</summary>
    static PositionCards.Entry Entry(JsonArray x)
    {
        int At(int i) => x[i]!.GetValue<int>();
        var (card, zone, mine) = (x[0]!.GetValue<string>(), x[1]!.GetValue<string>()[0], At(2) == 1);
        return x.Count == 3 ? new(card, zone, mine)
            : new(card, zone, mine, At(3) == 1, At(4) == 1, At(5), At(6), At(7), At(8), At(9), At(10) == 1, At(11) == 1, At(12), At(13));
    }
}
