using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using MTGDuel.Server;
using MTGDuel.Server.Hubs;
using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

/// <summary>The helps past the game itself: duels ended or skipped by whoever works on it, and bug reports from the world.</summary>
[Collection(WithCards.Name)]
public sealed class AidsTests(Cards cards) : IDisposable
{
    readonly List<int> _begun = [];
    readonly Aids _aids = cards.Services.GetRequiredService<Aids>();
    readonly Duels _duels = cards.Services.GetRequiredService<Duels>();
    readonly MatchRegistry _matches = cards.Services.GetRequiredService<MatchRegistry>();
    readonly string _reports = cards.Services.GetRequiredService<DuelSettings>().ReportsFolder;

    public void Dispose()
    {
        foreach (var id in _begun)
        {
            if (cards.Store.Playing(id) is { MatchId: { } match })
                _matches.Discard(match);
            cards.Store.End(id);
        }
    }

    MTGWorld.Server.PlayerView Begin()
    {
        var x = cards.Game.Begin(4, 7);
        _begun.Add(x.Id);
        return x;
    }

    static IEnumerable<(string, int)> Counts(MTGWorld.Server.PlayerView x) => x.Cards.Select(c => (c.Name, c.Count)).Order();

    void Asked(string match)
    {
        for (var i = 0; i < 6000 && _matches.Get(match).Snapshot(0).Prompt is null; i++)
            Thread.Sleep(10);
        Assert.NotNull(_matches.Get(match).Snapshot(0).Prompt);
    }

    [Fact]
    public void A_duel_that_is_skipped_never_was()
    {
        var x = Begin();
        var duel = _duels.Begin(x.Id, new Challenge("Juggernaut", "Juggernaut", 4, 34));
        Asked(duel.Match);
        var now = _aids.Skip(x.Id, duel.Id);
        Assert.Equal(x.Coins, now.Coins);
        Assert.Equal(Counts(x), Counts(now));
        Assert.Null(_duels.Current(x.Id));
        Assert.DoesNotContain(_matches.All, m => m.Id == duel.Match);
        Assert.Empty(cards.Ledger.Latest(x.Id, "duel", 5));
        // Asked again, or got up from afterwards, there is nothing more to it.
        _aids.Skip(x.Id, duel.Id);
        Assert.Null(_duels.Leave(x.Id, duel.Id).Won);
        Assert.NotEqual(duel.Id, _duels.Begin(x.Id, new Challenge("Serra Angel", "Serra Angel", 5, 20)).Id);
        Assert.Throws<RefusedException>(() => _aids.Skip(Begin().Id, duel.Id));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_duel_ended_as_won_or_lost_is_settled_like_any_other(bool won)
    {
        var x = Begin();
        var duel = _duels.Begin(x.Id, new Challenge("Juggernaut", "Juggernaut", 4, 34));
        Asked(duel.Match);
        Assert.True(_matches.Get(duel.Match).EndAs(0, won));
        for (var i = 0; i < 3000 && cards.Store.Ante(x.Id, duel.Id).Won is null; i++)
            Thread.Sleep(10);
        var outcome = _duels.Leave(x.Id, duel.Id);
        Assert.Equal(won, outcome.Won);
        Assert.Equal(won, cards.Ledger.Latest(x.Id, "duel", 1).Single().Get<bool?>("won"));
        if (won)
            Assert.Contains(outcome.Player.Cards, c => c.Name == duel.Theirs);
        Assert.Equal(won ? outcome.Card : duel.Yours, won ? duel.Theirs : outcome.Card);
        // Once it is over there is nothing left to skip.
        _aids.Skip(x.Id, duel.Id);
        Assert.Equal(won, cards.Store.Ante(x.Id, duel.Id).Won);
    }

    [Fact]
    public void A_report_from_the_world_is_a_new_file_marked_as_the_games()
    {
        Assert.StartsWith(Path.GetTempPath(), _reports);
        var x = Begin();
        var client = JsonSerializer.SerializeToElement(new { from = "world", world = new { place = "Havenfield", day = 3 } });
        var (one, two) = (_aids.Report(new(x.Id, "A lamp post", "stands in the door", "world", client)), _aids.Report(new(null, "", "No game was open", "interface", null)));
        Assert.NotEqual(one.File, two.File);
        var said = JsonNode.Parse(File.ReadAllText(Path.Combine(_reports, one.File)));
        Assert.Equal(("overworld", "world", "A lamp post", 7, "Havenfield"),
            ((string)said["game"], (string)said["category"], (string)said["title"], (int)said["world"]["seed"], (string)said["client"]["world"]["place"]));
        Assert.Throws<RefusedException>(() => _aids.Report(new(x.Id, "What kind?", "", "nonsense", null)));
        Assert.Throws<RefusedException>(() => _aids.Report(new(x.Id, " ", "", "world", null)));
        // The list of the duel service reads them with its own.
        Assert.Contains(MTGDuel.Server.Logs.BugReports.List(_reports), r => r.File == one.File && r.Category == "world");
    }
}
