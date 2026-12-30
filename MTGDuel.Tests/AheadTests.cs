using System.Collections.Concurrent;
using MTGDuel.Server.Bots;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Logs;
using MTGDuel.Server.Play;
using MTGDuel.Server.Views;
using MTGEngine.Core;
using Xunit;

namespace MTGDuel.Tests;

/// <summary>Matches in which a seat begins with something ahead, and with a life of its own: played, saved, taken up again and replayed.</summary>
public sealed class AheadTests(Corpus corpus) : IClassFixture<Corpus>
{
    /// <summary>Plays the first thing offered, and between games gives the same deck in again.</summary>
    sealed class Plain(int stopAfter = int.MaxValue) : IMatchSink
    {
        public readonly ConcurrentQueue<LogLine> Lines = new();
        public readonly ConcurrentQueue<SeatView> Views = new();
        public readonly ManualResetEventSlim Paused = new(), Done = new();
        public PromptView Waiting;
        int _answered, _submitted;

        public void View(Match match, int seat, SeatView view) => Views.Enqueue(view);
        public void Log(Match match, int seat, IReadOnlyList<LogLine> lines)
        {
            foreach (var line in lines)
                Lines.Enqueue(line);
        }

        public void Status(Match match, MatchStatus status)
        {
            if (status.Phase is "over" or "error")
                Done.Set();
            if (status.Phase == "sideboarding" && _submitted < status.GameNumber)
            {
                _submitted = status.GameNumber;
                Assert.Null(match.SubmitDeck(0, status.Seats[0].Main, status.Seats[0].Sideboard));
            }
        }

        public void Prompt(Match match, int seat, PromptView p)
        {
            if (p is null)
                return;
            if (_answered++ >= stopAfter)
            {
                Waiting ??= p;
                Paused.Set();
                return;
            }
            match.Human(seat).Answer(p.Kind switch
            {
                "action" => new PromptAnswer(p.Seq, Index: (p.Actions.FirstOrDefault(a => a.Kind == "land") ?? p.Actions.FirstOrDefault(a => a is { Kind: "cast", Disabled: false }) ?? p.Actions.First(a => a.Kind == "pass")).Index),
                "mulligan" or "yesno" => new PromptAnswer(p.Seq, Yes: true),
                "targets" or "bottom" => new PromptAnswer(p.Seq, Targets: p.Candidates.Take(p.Min).ToList()),
                "attackers" => new PromptAnswer(p.Seq, Objects: p.Attackers),
                "blockers" => new PromptAnswer(p.Seq, Blocks: []),
                "number" => new PromptAnswer(p.Seq, Number: p.Min),
                _ => new PromptAnswer(p.Seq),
            });
        }
    }

    const string Bears = "23 Grizzly Bears\n17 Forest\nSideboard\n4 Giant Growth", Undead = "20 Scathe Zombies\n10 Swamp\n10 Mountain";

    static MatchSetup Setup(int bestOf = 1, int seed = 5) => new(
    [
        new SeatSetup("You", true, null, null, Bears, Life: 6, Ahead: new SeatAhead(2, Worn: ["Darksteel Plate"])),
        new SeatSetup("Uncle Istvan", false, new BotSpec("heuristic"), null, Undead, Life: 9, Ahead: new SeatAhead(1, 1, ["drudge skeletons", "Air Elemental"])),
    ], bestOf, Seed: seed, House: ["Howling Mine", "Castle"]);

    static string Board(SeatView v) => $"{v.Turn} {v.Step} " + string.Join("; ", v.Players.Select(p => $"{p.Name} {p.Life} {p.LibraryCount} {p.Hand.Count}")) + "; " + string.Join(",", v.Objects.Where(o => o.Zone is "Battlefield" or "Command").Select(o => $"{o.Id}:{o.Name}:{o.Controller}").Order());

    [Fact]
    public void Each_begins_with_what_was_set_out_and_the_log_says_so_and_replays()
    {
        var sink = new Plain();
        var match = new Match(Setup(), corpus.Catalog, corpus.Settings, sink, "test");
        match.Start();
        Assert.True(sink.Done.Wait(TimeSpan.FromMinutes(3)));
        var status = match.Status();
        Assert.Null(status.Error);
        var texts = sink.Lines.Select(x => x.Text).ToList();
        Assert.Contains("You begin with two Forests in play", texts);
        Assert.Contains("You wear Darksteel Plate (Creatures you control get +0/+1.)", texts);
        Assert.Contains("Uncle Istvan begins with a Mountain, a Drudge Skeletons and an Air Elemental in play, and an extra card", texts);
        Assert.Contains(texts, x => x.StartsWith("The rule of the house: Howling Mine (At the beginning of each player's draw step,"));
        Assert.Contains(texts, x => x.StartsWith("Howling Mine triggered"));
        Assert.DoesNotContain(texts, x => x.StartsWith("Air Elemental entered") || x.Contains(" got a "));
        var first = sink.Views.First();
        Assert.Equal([(6, 2, 7), (9, 3, 8)], first.Players.OrderBy(p => p.Name == "You" ? 0 : 1).Select(p => (p.Life, first.Objects.Count(o => o.Zone == "Battlefield" && o.Controller == p.Id), p.Hand.Count)));
        // Castle says "you", so there is one for each.
        Assert.Equal(["Castle", "Castle", "Darksteel Plate", "Howling Mine"], first.Objects.Where(o => o.Zone == "Command").Select(o => o.Name).Order());
        Assert.Equal([(true, "You")], first.Objects.Where(o => o.Name == "Darksteel Plate").Select(o => (o.House is null, first.Players.Single(p => p.Id == o.Controller).Name)));

        var replay = GameReplay.Read(status.Games[0].LogPath);
        var again = replay.Run(corpus.Catalog);
        Assert.Equal(((int)replay.End["turns"], (int?)replay.End["winner"]), (again.State.Turn, again.State.Winner?.Value));
        Assert.Equal(status.Games[0].WinnerSeat is null ? null : sink.Views.Last().Players.Select(p => p.Life), again.State.Players.Select(p => p.Life));
        Assert.Equal("game over", ReplayFrames.Build(status.Games[0].LogPath, corpus.Catalog, 0, reveal: false)[^1].Description);
    }

    [Fact]
    public void A_match_with_a_head_start_goes_on_after_a_restart()
    {
        var store = new MatchStore(corpus.Settings.MatchesFolder);
        var sink = new Plain(stopAfter: 5);
        var match = new Match(Setup(), corpus.Catalog, corpus.Settings, sink, "test", store: store);
        match.Start();
        Assert.True(sink.Paused.Wait(TimeSpan.FromMinutes(2)));
        var board = Board(match.Snapshot(0).View);
        match.FlushLog();
        var record = Assert.Single(store.All(), x => x.Id == match.Id);
        match.Close();
        Assert.True(sink.Done.Wait(TimeSpan.FromMinutes(1)));
        Assert.Equal((1, 1, "drudge skeletons,Air Elemental"), (record.Setup.Seats[1].Ahead.Lands, record.Setup.Seats[1].Ahead.Cards, string.Join(",", record.Setup.Seats[1].Ahead.InPlay)));

        var later = new Plain(stopAfter: 0);
        var resumed = new Match(record.Setup, corpus.Catalog, corpus.Settings, later, "test", store: store, resume: record);
        resumed.Start();
        Assert.True(later.Paused.Wait(TimeSpan.FromMinutes(2)));
        Assert.Equal((sink.Waiting.Kind, sink.Waiting.Text, board), (later.Waiting.Kind, later.Waiting.Text, Board(resumed.Snapshot(0).View)));
        Assert.Contains(later.Lines, x => x.Text.StartsWith("Resumed after a server restart: all "));
        resumed.Close();
        Assert.True(later.Done.Wait(TimeSpan.FromMinutes(1)));
    }

    [Fact]
    public void Every_game_of_a_best_of_three_begins_so()
    {
        var sink = new Plain();
        var match = new Match(Setup(bestOf: 3), corpus.Catalog, corpus.Settings, sink, "test");
        match.Start();
        Assert.True(sink.Done.Wait(TimeSpan.FromMinutes(5)));
        var status = match.Status();
        Assert.Null(status.Error);
        Assert.Equal(2, status.Score.Max());
        Assert.InRange(status.Games.Count, 2, 6);
        Assert.Equal(status.Games.Count, sink.Lines.Count(x => x.Text == "You begin with two Forests in play"));
        foreach (var game in sink.Views.GroupBy(x => x.GameNumber))
            Assert.Equal([6, 9], game.First().Players.OrderBy(p => p.Name == "You" ? 0 : 1).Select(p => p.Life));
    }

    [Fact]
    public void A_card_nobody_knows_is_refused_before_the_match_begins()
    {
        var setup = Setup();
        Assert.Throws<ArgumentException>(() => new Match(setup with { House = ["The Rules of the Moon"] }, corpus.Catalog, corpus.Settings, new Plain(), "test"));
        Assert.Throws<ArgumentException>(() => new Match(setup with { Seats = [setup.Seats[0] with { Ahead = new SeatAhead(InPlay: ["A Large Cake"]) }, setup.Seats[1]] }, corpus.Catalog, corpus.Settings, new Plain(), "test"));
    }

    [Theory]
    [InlineData("Swamp,Drudge Skeletons", 0, "a Swamp and a Drudge Skeletons in play")]
    [InlineData("Plains,Plains", 2, "two Plains in play, and two extra cards")]
    [InlineData("Island,Icy Manipulator,Mountain", 0, "an Island, an Icy Manipulator and a Mountain in play")]
    [InlineData("", 1, "an extra card")]
    public void A_head_start_in_words(string inPlay, int cards, string says) => Assert.Equal(says, HeadStartWording.Of(inPlay.Split(',', StringSplitOptions.RemoveEmptyEntries), cards));
}
