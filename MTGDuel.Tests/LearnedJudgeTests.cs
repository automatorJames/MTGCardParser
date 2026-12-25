using MTGDuel.Server.Bots;
using MTGEngine.Agents.Evaluation;
using MTGEngine.Core;
using Xunit;

namespace MTGDuel.Tests;

/// <summary>The learned judge has a say only where the decks are of cards it was trained on.</summary>
public sealed class LearnedJudgeTests
{
    static PolicyModel Small()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "MTGCardParser.sln")))
            folder = folder.Parent;
        return PolicyModel.Load(Path.Combine(folder.FullName, "MTGEngine.Tests", "Models", "policy-small.json"));
    }

    static Deck Of(params string[] cards) => new("deck", [.. cards.Select(x => new CardDefinition(x, ManaCost.Parse("{1}"), [], ["Creature"], [], 1, 1, null, [], [], []))]);

    [Fact]
    public void It_judges_only_decks_whose_cards_it_knows()
    {
        var model = Small();
        var known = new[] { "Arabella, Abandoned Doll", "Bashful Beastie", "Broodspinner" };
        Assert.All(known, x => Assert.True(model.Knows(x)));
        Assert.Same(model, BotFactory.JudgeFor(model, [Of(known)]));
        Assert.Null(BotFactory.JudgeFor(model, [Of("No Such Card", "Nor This One")]));
        Assert.Null(BotFactory.JudgeFor(model, []));
        Assert.Null(BotFactory.JudgeFor(null, [Of(known)]));
    }

    [Fact]
    public void The_trained_policy_speaks_only_of_decks_it_and_its_judge_know()
    {
        var model = Small();
        Assert.NotNull(BotFactory.PolicyFor((model, model), [Of("Arabella, Abandoned Doll", "Bashful Beastie")]));
        Assert.Null(BotFactory.PolicyFor((model, model), [Of("No Such Card", "Nor This One")]));
        Assert.Null(BotFactory.PolicyFor(null, [Of("Arabella, Abandoned Doll")]));
        // Without the files beside the server, asking for it changes nothing: the bot plays as it did.
        Assert.NotNull(BotFactory.Create(new("search", new Dictionary<string, string> { ["policy"] = "24" }), 1, null));
    }
}
