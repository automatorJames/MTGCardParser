using System.Text.Json.Nodes;
using MTGEngine.Agents.Evaluation;

namespace MTGEngine.Tests;

/// <summary>The learned player carried out here against what the trainer's own network says (Models/policy-small*, written by tools/model/policyexport.py small).</summary>
public class PolicyModelTests
{
    static string At(string file) => Path.Combine(AppContext.BaseDirectory, "Models", file);

    static readonly PolicyModel Model = PolicyModel.Load(At("policy-small.json"));
    static readonly string[] Examples = File.ReadAllLines(At("policy-small.examples.jsonl"));

    [Fact]
    public void Answers_as_the_network_it_was_written_from()
    {
        Assert.True(Examples.Length >= 20);
        foreach (var line in Examples)
        {
            var x = JsonNode.Parse(line)!;
            var (wins, worth) = Model.Raw(PolicyInput.FromJson(line));
            var expected = x["worth"]!.AsArray().Select(v => v!.GetValue<double>()).ToArray();
            Assert.InRange(wins - x["wins"]!.GetValue<double>(), -1e-4, 1e-4);
            Assert.Equal(expected.Length, worth.Length);
            Assert.All(worth.Zip(expected), v => Assert.InRange(v.First - v.Second, -1e-4, 1e-4));
        }
    }

    [Fact]
    public void Cards_it_never_saw_and_an_empty_board_dont_break_it()
    {
        var input = PolicyInput.FromJson(Examples[0]);
        var strange = input with { Cards = [.. input.Cards.Select(x => x with { Card = "No Such Card" })], Options = [.. input.Options.Select(x => x with { Card = "No Such Card", Targets = [200, -7], Ability = 40 })] };
        foreach (var x in new[] { strange, input with { Cards = [], Combat = [] }, input with { Options = [] }, input with { Cards = [.. Enumerable.Repeat(input.Cards, 12).SelectMany(c => c)] } })
        {
            var (value, options) = Model.Evaluate(x);
            Assert.InRange(value, 0, 1);
            Assert.Equal(x.Options.Count, options.Length);
            Assert.All(options, v => Assert.True(double.IsFinite(v)));
        }
    }
}
