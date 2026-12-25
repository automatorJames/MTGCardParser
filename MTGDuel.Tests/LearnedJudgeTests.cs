using MTGDuel.Server.Bots;
using MTGEngine.Agents.Evaluation;
using MTGEngine.Agents.Search;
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

    // The judge of close choices comes with the server; without it, or with one that can't be read, the evaluation judges them alone.
    [Fact]
    public void Close_choices_are_played_out_when_asked_for_and_without_their_judge_too()
    {
        var shipped = BotFactory.CloseJudgeAt(Path.Combine(AppContext.BaseDirectory, "close-judge.json"));
        Assert.NotNull(shipped?.Cards);
        Assert.Same(shipped, BotFactory.CloseJudgeFor(shipped, [Of("Arabella, Abandoned Doll", "Bashful Beastie")]));
        Assert.Null(BotFactory.CloseJudgeFor(shipped, [Of("No Such Card", "Nor This One")]));
        Assert.Null(BotFactory.CloseJudgeFor(shipped, null));
        Assert.Null(BotFactory.CloseJudgeFor(null, [Of("Arabella, Abandoned Doll")]));
        Assert.Null(BotFactory.CloseJudgeAt(Path.Combine(AppContext.BaseDirectory, "no-such-judge.json")));
        var broken = Path.GetTempFileName();
        try
        {
            File.WriteAllText(broken, "not a judge");
            Assert.Null(BotFactory.CloseJudgeAt(broken));
        }
        finally
        {
            File.Delete(broken);
        }

        SearchAgent Bot(params (string Key, string Value)[] settings) => (SearchAgent)BotFactory.Create(new("search", settings.ToDictionary(x => x.Key, x => x.Value)), 1, [Of("No Such Card", "Nor This One")]);
        // As it won its match, unless told not to.
        Assert.IsType<SearchAgent>(Bot().StrongPlayer(5));
        Assert.Null(Bot(("closedeals", "0"), ("closeplans", "4")).StrongPlayer);
        Assert.IsType<SearchAgent>(Bot(("closedeals", ""), ("closeseconds", "")).StrongPlayer(5));
        var asked = Bot(("closedeals", "2"), ("closewithin", "0.04"));
        Assert.IsType<SearchAgent>(asked.StrongPlayer(5));
        Assert.Null(((SearchAgent)asked.StrongPlayer(5)).StrongPlayer);
    }
}
