using System.Collections.Concurrent;
using System.Collections.Immutable;
using MTGDuel.Server.Bots;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Logs;
using MTGDuel.Server.Play;
using MTGDuel.Server.Views;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Core;
using MTGRulesIR.Model;
using Xunit;
using Zone = MTGEngine.Core.Zone;

namespace MTGDuel.Tests;

/// <summary>A companion on the duel's screen: asked for before the game, seen by both, fetched by a button, told in the log, and replayed from it.</summary>
public sealed class CompanionTests(Corpus corpus) : IClassFixture<Corpus>
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    const string Jegantha = "Jegantha, the Wellspring";

    /// <summary>A catalog of Jegantha and basic lands, its companion line read or left (as it was before companions were played), whatever the corpus says.</summary>
    DeckCatalog Catalog(bool read)
    {
        var path = Path.Combine(corpus.Settings.MatchesFolder, $"companion-{Guid.NewGuid():N}.jsonl");
        Directory.CreateDirectory(corpus.Settings.MatchesFolder);
        File.WriteAllLines(path, File.ReadLines(corpus.Settings.RulesPath).Where(x => new[] { Jegantha, "Mountain", "Forest" }.Any(name => x.StartsWith($"{{\"Name\":\"{name}\"")))
            .Select(x => IrJson.Deserialize<CardRules>(x)).Select(card => card with
            {
                Lines = [.. card.Lines.Select(line => !line.Text.StartsWith("companion") ? line : line with { Abilities = read ? [new StaticAbility(new Companion(Deck: DeckCondition.NoManaSymbolTwice))] : [] })]
            }).Select(x => IrJson.Serialize(x)));
        return new DeckCatalog(path, corpus.Settings.DecksFolder);
    }

    static MatchSetup Setup => new([new SeatSetup("Human", true, null, null, "30 Mountain\n30 Forest\nSideboard\n1 " + Jegantha), new SeatSetup("Bot", false, new BotSpec("heuristic"), null, "60 Mountain\nSideboard\n1 " + Jegantha)], Seed: 3);

    /// <summary>Plays a land a turn, and its companion as soon as it may: into the hand, and then onto the battlefield.</summary>
    sealed class Player(int stopAfter = int.MaxValue) : IMatchSink
    {
        public readonly ConcurrentQueue<LogLine> Lines = new();
        public readonly ConcurrentQueue<PromptView> Prompts = new();
        public readonly ConcurrentQueue<SeatView> Views = new();
        public readonly ManualResetEventSlim Done = new(), Paused = new();
        public MatchStatus Last;
        public SeatView AtTheQuestion;
        public void View(Match match, int seat, SeatView view) => Views.Enqueue(view);
        public void Log(Match match, int seat, IReadOnlyList<LogLine> lines) => lines.ToList().ForEach(Lines.Enqueue);
        public void Status(Match match, MatchStatus status)
        {
            Last = status;
            if (status.Phase is "over" or "error")
                Done.Set();
        }

        public void Prompt(Match match, int seat, PromptView p)
        {
            if (p is null)
                return;
            Prompts.Enqueue(p);
            if (Prompts.Count > stopAfter)
            {
                Paused.Set();
                return;
            }
            if (p.Text == Game.CompanionPrompt)
                AtTheQuestion = match.PlayerView(seat);
            match.Human(seat).Answer(p.Kind switch
            {
                "action" => new PromptAnswer(p.Seq, Index: (p.Actions.FirstOrDefault(x => x.Text.StartsWith("Put your companion")) ?? p.Actions.FirstOrDefault(x => x.Kind == "land" || x.Text.StartsWith("Play "))
                    ?? p.Actions.FirstOrDefault(x => x.Kind == "cast") ?? p.Actions.First(x => x.Kind == "pass")).Index),
                "mulligan" => new PromptAnswer(p.Seq, Yes: true),
                "targets" or "bottom" => new PromptAnswer(p.Seq, Targets: p.Candidates.Take(Math.Max(p.Min, 1)).ToList()),
                _ => new PromptAnswer(p.Seq),
            });
        }
    }

    [Fact]
    public void A_match_asks_for_the_companion_fetches_it_by_a_button_tells_of_it_and_replays()
    {
        var catalog = Catalog(read: true);
        var sink = new Player();
        var match = new Match(Setup, catalog, corpus.Settings, sink, "test");
        match.Start();
        Assert.True(sink.Done.Wait(TimeSpan.FromMinutes(2)), "the match didn't finish");
        Assert.Equal("over", sink.Last.Phase);

        // The question comes first, and the card it offers is there to be shown by name.
        var asked = Assert.Single(sink.Prompts, x => x.Text == Game.CompanionPrompt);
        Assert.Same(sink.Prompts.First(), asked);
        Assert.Equal(("targets", 0, 1), (asked.Kind, asked.Min, asked.Max));
        Assert.Contains(sink.AtTheQuestion.Objects, x => x.Id == Assert.Single(asked.Candidates).Object && x is { Name: Jegantha, Zone: "Outside" });

        var button = Assert.Single(sink.Prompts.SelectMany(x => x.Actions ?? []).Where(x => x.Text.Contains("companion")).Select(x => (x.Kind, x.Object, x.Text)).Distinct());
        Assert.Equal(("other", null, "Put your companion, Jegantha, the Wellspring, into your hand ({3})"), button);

        var told = sink.Lines.Select(x => x.Text).Where(x => x.Contains("companion")).ToList();
        Assert.Contains("You revealed your companion: Jegantha, the Wellspring", told);
        Assert.Contains("Bot revealed their companion: Jegantha, the Wellspring", told);
        Assert.Contains("You paid {3} and put your companion, Jegantha, the Wellspring, into your hand", told);

        var replay = GameReplay.Read(Assert.Single(sink.Last.Games).LogPath);
        var again = replay.Run(catalog);
        Assert.Equal(((int)replay.End["turns"], (int?)replay.End["winner"]), (again.State.Turn, again.State.Winner?.Value));
        Assert.Contains(again.Log, x => x is CompanionTaken);
    }

    [Fact]
    public void A_match_with_a_companion_goes_on_after_a_restart_and_one_from_before_companions_too()
    {
        foreach (var then in new[] { true, false })
        {
            var store = new MatchStore(Path.Combine(corpus.Settings.MatchesFolder, Guid.NewGuid().ToString("N")));
            var sink = new Player(stopAfter: 5);
            var match = new Match(Setup, Catalog(read: then), corpus.Settings, sink, "test", store: store);
            match.Start();
            Assert.True(sink.Paused.Wait(TimeSpan.FromMinutes(1)));
            var (prompt, view) = (sink.Prompts.Last(), match.Snapshot(0).View);
            match.FlushLog();
            var record = Assert.Single(store.All(), x => x.Id == match.Id);
            match.Close();
            Assert.True(sink.Done.Wait(TimeSpan.FromMinutes(1)));

            var later = new Player(stopAfter: 0);
            var resumed = new Match(record.Setup, Catalog(read: true), corpus.Settings, later, "test", store: store, resume: record);
            resumed.Start();
            Assert.True(later.Paused.Wait(TimeSpan.FromMinutes(1)));
            var now = resumed.Snapshot(0).View;
            Assert.Equal((prompt.Kind, prompt.Text, view.Turn), (later.Prompts.First().Kind, later.Prompts.First().Text, now.Turn));
            Assert.Equal(view.Players.Select(x => (x.Hand.Count, x.Companion is null)), now.Players.Select(x => (x.Hand.Count, x.Companion is null)));
            Assert.Equal(then, now.Players.Any(x => x.Companion is not null));
            resumed.Close();
            Assert.True(later.Done.Wait(TimeSpan.FromMinutes(1)));
        }
    }

    [Fact]
    public void A_game_logged_before_companions_replays_with_none_revealed()
    {
        var sink = new Player();
        var match = new Match(Setup, Catalog(read: false), corpus.Settings, sink, "test");
        match.Start();
        Assert.True(sink.Done.Wait(TimeSpan.FromMinutes(2)), "the match didn't finish");
        var replay = GameReplay.Read(Assert.Single(sink.Last.Games).LogPath);
        var again = replay.Run(Catalog(read: true));
        Assert.Equal(((int)replay.End["turns"], (int?)replay.End["winner"]), (again.State.Turn, again.State.Winner?.Value));
        Assert.DoesNotContain(again.Log, x => x is CompanionRevealed);
    }

    [Fact]
    public void The_opponent_sees_the_companion_revealed_and_nothing_else_outside_the_game()
    {
        var catalog = Catalog(read: true);
        var (jegantha, mountain) = (catalog.Definition(Jegantha), catalog.Definition("Mountain"));
        var game = Game.Start([new Deck("A", Enumerable.Repeat(mountain, 60).ToImmutableList(), [mountain, jegantha]), new Deck("B", Enumerable.Repeat(mountain, 60).ToImmutableList())], [new HeuristicAgent(1), new HeuristicAgent(2)], 3);
        var companion = game.State.CompanionOf(P0).Id.Value;
        var context = new ViewProjector.Context("m", 1, p => p.Value, _ => null, new Dictionary<ObjectId, List<string>>());
        SeatView Seen(PlayerId by) => ViewProjector.Project(game.State, by, context);
        Assert.Equal([(companion, Jegantha)], Seen(P1).Objects.Where(x => x.Zone == "Outside").Select(x => (x.Id, x.Name)));
        Assert.Equal(2, Seen(P0).Objects.Count(x => x.Zone == "Outside"));
        Assert.Equal([companion, null], Seen(P1).Players.OrderBy(x => x.Id).Select(x => x.Companion));
        // In the hand it is no companion any more, but the other player still knows it there.
        game.Emit(new CompanionTaken(P0, new ObjectId(companion)));
        game.MoveToZone(new ObjectId(companion), Zone.Hand, P0);
        Assert.All(Seen(P1).Players, x => Assert.Null(x.Companion));
        Assert.Contains(Seen(P1).Objects, x => x is { Name: Jegantha, Zone: "Hand" });
    }

    [Theory]
    [InlineData(null, "60 Mountain", false)]
    [InlineData(40, "60 Mountain", true)]
    public void The_fewest_cards_of_a_match_are_kept_in_the_log(int? fewest, string deck, bool met)
    {
        var sink = new Player(stopAfter: 0);
        var catalog = Catalog(read: true);
        var match = new Match(new MatchSetup([new SeatSetup("Human", true, null, null, deck), new SeatSetup("Bot", false, new BotSpec("heuristic"), null, deck)], Seed: 3, Fewest: fewest), catalog, corpus.Settings, sink, "test");
        match.Start();
        Assert.True(sink.Paused.Wait(TimeSpan.FromMinutes(1)));
        match.Close();
        Assert.True(sink.Done.Wait(TimeSpan.FromMinutes(1)));
        var header = GameReplay.Read(Assert.Single(sink.Last.Games).LogPath).Header;
        Assert.Equal(met ? [40, 40] : null, header.Fewest);
    }
}
