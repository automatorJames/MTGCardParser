using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using MTGDuel.Server;
using MTGDuel.Server.Bots;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Logs;
using MTGDuel.Server.Play;
using MTGDuel.Server.Views;
using Xunit;
using Xunit.Abstractions;

namespace MTGDuel.Tests;

/// <summary>The corpus and net decks, loaded once (a few seconds); the tests need the full rules file the server plays from.</summary>
public sealed class Corpus
{
    public DuelSettings Settings { get; }
    public DeckCatalog Catalog { get; }

    public Corpus()
    {
        // Everything the tests write goes to a folder of their own, never the player's games, decks or reports.
        var scratch = Path.Combine(Path.GetTempPath(), "MTGDuelTests", Guid.NewGuid().ToString("N"));
        Settings = new DuelSettings
        {
            BotActionDelayMs = 0,
            LogsFolder = Path.Combine(scratch, "games"),
            UserDecksFolder = Path.Combine(scratch, "decks"),
            ReportsFolder = Path.Combine(scratch, "reports"),
            MatchesFolder = Path.Combine(scratch, "matches"),
        };
        Settings.ResolveAgainst(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../MTGDuel.Server")));
        Catalog = new DeckCatalog(Settings.RulesPath, Settings.DecksFolder);
    }
}

/// <summary>
/// Whole matches through <see cref="Match"/>, a scripted "human" answering its prompts as a browser would, and the
/// saved log replayed through the engine to the same end.
/// </summary>
public sealed class MatchTests(Corpus corpus, ITestOutputHelper output) : IClassFixture<Corpus>
{
    /// <summary>Answers each prompt as a careless human would: plays things at random, attacks with everything, never blocks.</summary>
    sealed class ScriptedHuman(int seed, bool tapFirst = false, int stopAfter = int.MaxValue) : IMatchSink
    {
        /// <summary>The prompt it stopped at (after <c>stopAfter</c> answers), left unanswered.</summary>
        public PromptView Waiting;
        public readonly ManualResetEventSlim Paused = new();
        readonly Random _rng = new(seed);
        /// <summary>Times it tapped a land by hand and then cast a spell with that mana in the pool.</summary>
        public int CastFromPool;
        bool _tapped;
        public readonly ConcurrentQueue<MatchStatus> Statuses = new();
        public readonly ConcurrentQueue<SeatView> Views = new();
        public readonly ConcurrentQueue<LogLine> Lines = new();
        public readonly ManualResetEventSlim Done = new();
        public int Prompts;

        public void View(Match match, int seat, SeatView view) => Views.Enqueue(view);
        public void Log(Match match, int seat, IReadOnlyList<LogLine> lines)
        {
            foreach (var line in lines)
                Lines.Enqueue(line);
        }

        public void Status(Match match, MatchStatus status)
        {
            Statuses.Enqueue(status);
            if (status.Phase is "over" or "error")
                Done.Set();
        }

        public void Prompt(Match match, int seat, PromptView prompt)
        {
            if (prompt is null)
                return;
            if (Prompts >= stopAfter)
            {
                Waiting ??= prompt;
                Paused.Set();
                return;
            }
            Prompts++;
            var answer = prompt.Kind switch
            {
                // Tapping by hand: one land, then a spell if there is one (paid from the pool first, the rest tapped for it).
                "action" when tapFirst && !_tapped && prompt.Actions.Any(x => x.Kind == "cast") && prompt.Actions.FirstOrDefault(x => x.Kind == "mana") is { } tap
                    => Tapping(prompt.Seq, tap.Index),
                "action" when tapFirst && _tapped && prompt.Actions.FirstOrDefault(x => x.Kind == "cast") is { } cast
                    => Casting(prompt.Seq, cast.Index),
                "action" => new PromptAnswer(prompt.Seq, Index: _rng.NextDouble() < 0.3 ? prompt.Actions.First(x => x.Kind == "pass").Index : prompt.Actions[_rng.Next(prompt.Actions.Count)].Index),
                "mulligan" => new PromptAnswer(prompt.Seq, Yes: true),
                "targets" or "bottom" => new PromptAnswer(prompt.Seq, Targets: prompt.Candidates.Take(prompt.Min).ToList()),
                "attackers" => new PromptAnswer(prompt.Seq, Objects: prompt.Attackers),
                "blockers" => new PromptAnswer(prompt.Seq, Blocks: []),
                "yesno" => new PromptAnswer(prompt.Seq, Yes: _rng.Next(2) == 0),
                "number" => new PromptAnswer(prompt.Seq, Number: prompt.Min),
                _ => new PromptAnswer(prompt.Seq),
            };
            match.Human(seat).Answer(answer);
        }

        PromptAnswer Tapping(long seq, int index)
        {
            _tapped = true;
            return new PromptAnswer(seq, Index: index);
        }

        PromptAnswer Casting(long seq, int index)
        {
            _tapped = false;
            CastFromPool++;
            return new PromptAnswer(seq, Index: index);
        }
    }

    [Fact]
    public void Net_decks_load_and_some_are_playable()
    {
        var decks = corpus.Catalog.NetDecks;
        foreach (var format in decks.GroupBy(x => x.Format))
            output.WriteLine($"{format.Key}: {format.Count(x => x.Playable)} of {format.Count()} playable: {string.Join(", ", format.Where(x => x.Playable).Select(x => x.Id))}");
        Assert.NotEmpty(decks);
        Assert.Contains(decks, x => x.Playable);
        Assert.All(decks, x => Assert.True(x.MainCount >= 40, $"{x.Id} has {x.MainCount} cards"));
    }

    string Deck(string archetype) => corpus.Catalog.NetDecks.First(x => x.Playable && x.Id.Contains(archetype)).Id;

    [Fact]
    public void A_human_plays_a_bot_and_the_log_replays_to_the_same_end()
    {
        var sink = new ScriptedHuman(3);
        var setup = new MatchSetup([new SeatSetup("Human", true, null, Deck("premodern/goblins")), new SeatSetup("Bot", false, new BotSpec("heuristic"), Deck("premodern/white-weenie"))], Seed: 11);
        var match = new Match(setup, corpus.Catalog, corpus.Settings, sink, "test");
        match.Start();
        Assert.True(sink.Done.Wait(TimeSpan.FromMinutes(3)), "the match didn't finish");
        var status = sink.Statuses.Last();
        output.WriteLine($"{status.Phase}: {string.Join("; ", status.Games.Select(g => $"game {g.GameNumber} won by seat {g.WinnerSeat} ({g.Reason}) on turn {g.Turns}"))} after {sink.Prompts} prompts, {sink.Views.Count} views");
        Assert.Equal("over", status.Phase);
        Assert.Null(status.Error);
        var game = Assert.Single(status.Games);
        Assert.True(sink.Prompts > 10);
        Assert.Contains(sink.Lines, x => x.Kind == "cast");
        // The human never sees the bot's hand, but for a card the bot has shown them (found with Enlightened Tutor and drawn since).
        var shown = sink.Lines.Where(x => x.Kind is "reveal" or "search" && x.Text is not null).Select(x => x.Text).ToList();
        output.WriteLine($"shown: {string.Join(" / ", shown)}");
        Assert.All(sink.Views, v => Assert.All(v.Objects.Where(o => o.Zone == "Hand" && o.Owner != v.Viewer && !o.Hidden), o => Assert.Contains(shown, x => x.Contains(o.Name))));

        var replay = GameReplay.Read(game.LogPath);
        var replayed = replay.Run(corpus.Catalog);
        output.WriteLine($"replayed {replay.Answers.Count} answers to turn {replayed.State.Turn}");
        Assert.Equal((int)replay.End["turns"], replayed.State.Turn);
        Assert.Equal((int?)replay.End["winner"], replayed.State.Winner?.Value);

        // The replay viewer's frames, from the human's seat: hidden cards stay hidden unless revealed.
        var frames = ReplayFrames.Build(game.LogPath, corpus.Catalog, 0, reveal: false);
        output.WriteLine($"{frames.Count} replay frames");
        Assert.True(frames.Count > 10);
        Assert.Equal("game over", frames[^1].Description);
        Assert.Contains(frames, f => f.View.Objects.Any(o => o.Zone == "Hand" && o.Owner != f.View.Viewer && o.Hidden));
        Assert.DoesNotContain(ReplayFrames.Build(game.LogPath, corpus.Catalog, 0, reveal: true), f => f.View.Objects.Any(o => o.Hidden && o.Zone == "Hand"));
    }

    /// <summary>The board as the seat sees it: enough to tell two games apart.</summary>
    static string Board(SeatView v) => $"turn {v.Turn} {v.Step} active {v.ActivePlayer}; "
        + string.Join("; ", v.Players.Select(p => $"{p.Name} {p.Life} life, {p.LibraryCount} library, hand {p.Hand.Count}, graveyard {string.Join(",", p.Graveyard)}"))
        + "; " + string.Join(", ", v.Objects.Where(o => o.Zone is "Battlefield" or "Stack").OrderBy(o => o.Id).Select(o => $"{o.Id}:{o.Name}:{o.Controller}:{o.Zone}"));

    /// <summary>Plays a match partway (a scripted human, stopping at a prompt), then closes it, returning its saved record and where it stopped.</summary>
    (MatchRecord Record, PromptView Waiting, string Board, MatchStore Store) PlayedPartway(int answers)
    {
        var store = new MatchStore(corpus.Settings.MatchesFolder);
        var sink = new ScriptedHuman(5, stopAfter: answers);
        var setup = new MatchSetup([new SeatSetup("Human", true, null, Deck("premodern/goblins")), new SeatSetup("Bot", false, new BotSpec("heuristic"), Deck("premodern/white-weenie"))], Seed: 17);
        var match = new Match(setup, corpus.Catalog, corpus.Settings, sink, "test", store: store);
        match.Start();
        WaitHandle.WaitAny([sink.Paused.WaitHandle, sink.Done.WaitHandle], TimeSpan.FromMinutes(2));
        Assert.True(sink.Paused.IsSet, $"the human was never asked enough: {sink.Prompts} prompts, {sink.Statuses.LastOrDefault()?.Phase} {sink.Statuses.LastOrDefault()?.Error}");
        var board = Board(match.Snapshot(0).View);
        // Where the playtest dashboard says the game stands (from the live match, not its log): the turn and step it waits at.
        var view = match.Snapshot(0).View;
        Assert.NotNull(match.Progress);
        Assert.Equal((view.Turn, view.Step.ToString()), (match.Progress.Turn, match.Progress.Step));
        Assert.True(match.Progress.ChangedUtc <= match.Progress.LastDecisionUtc);
        match.FlushLog();
        // As the server stopping leaves it: the record (read before the match is closed, which forgets it).
        var record = Assert.Single(store.All(), x => x.Id == match.Id);
        match.Close();
        Assert.True(sink.Done.Wait(TimeSpan.FromMinutes(1)));
        Assert.DoesNotContain(store.All(), x => x.Id == match.Id);
        return (record, sink.Waiting, board, store);
    }

    // The user's game stood open for three hours without a move; a publish then forgot it as one left long ago.
    [Fact]
    public void A_match_someone_is_at_when_the_server_stops_is_taken_up_again_however_long_ago_its_last_move_was()
    {
        var folder = Directory.CreateTempSubdirectory("matches").FullName;
        try
        {
            var (store, now, hour) = (new MatchStore(folder), DateTime.UtcNow, TimeSpan.FromHours(1));
            var log = Path.Combine(folder, "game.jsonl");
            File.WriteAllText(log, "{}\n");
            File.SetLastWriteTimeUtc(log, now.AddHours(-3));
            foreach (var id in new[] { "open", "left" })
                store.Save(new MatchRecord(id, new MatchSetup([]), [], [], [], log, now.AddHours(-3)));
            MatchRecord Of(string id) => store.All().Single(x => x.Id == id);
            Assert.True(MatchStore.LongAgo(Of("open"), now, hour));
            store.InPlayUntil("open", now);
            store.InPlayUntil("gone", now);
            Assert.False(MatchStore.LongAgo(Of("open"), now.AddMinutes(2), hour));
            Assert.True(MatchStore.LongAgo(Of("open"), now.AddHours(2), hour));
            Assert.True(MatchStore.LongAgo(Of("left"), now, hour));
            Assert.Equal((log, 2), (Of("open").CurrentLog, store.All().Count()));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_match_saved_and_left_is_kept_and_goes_on_where_it_was()
    {
        var store = new MatchStore(corpus.Settings.MatchesFolder);
        var setup = new MatchSetup([new SeatSetup("Human", true, null, Deck("premodern/goblins")), new SeatSetup("Bot", false, new BotSpec("heuristic"), Deck("premodern/white-weenie"))], Seed: 23);
        var sink = new ScriptedHuman(5, stopAfter: 10);
        var match = new Match(setup, corpus.Catalog, corpus.Settings, sink, "test", store: store);
        match.Start();
        Assert.True(sink.Paused.Wait(TimeSpan.FromMinutes(2)));
        var (board, waiting) = (Board(match.Snapshot(0).View), sink.Waiting);
        Assert.True(match.SaveForLater());
        Assert.True(sink.Done.Wait(TimeSpan.FromMinutes(1)));
        Assert.False(match.SaveForLater());
        // Closed, but kept.
        var record = Assert.Single(store.Kept(), x => x.Id == match.Id);
        Assert.Empty(record.Games);

        var again = new ScriptedHuman(5, stopAfter: 0);
        var resumed = new Match(record.Setup, corpus.Catalog, corpus.Settings, again, "test", store: store, resume: record with { Kept = false });
        resumed.Start();
        Assert.True(again.Paused.Wait(TimeSpan.FromMinutes(2)));
        Assert.Equal((waiting.Kind, waiting.Text, board), (again.Waiting.Kind, again.Waiting.Text, Board(resumed.Snapshot(0).View)));
        Assert.DoesNotContain(store.Kept(), x => x.Id == match.Id);
        // Left without saving: nothing is.
        resumed.Close();
        Assert.True(again.Done.Wait(TimeSpan.FromMinutes(1)));
        Assert.DoesNotContain(store.All(), x => x.Id == match.Id);
    }

    // The user's reports: who goes first was told nowhere, and after the game one likes to see what would have been drawn.
    [Fact]
    public void Who_goes_first_is_told_and_the_next_cards_are_shown_once_the_game_is_over()
    {
        var setup = new MatchSetup([new SeatSetup("Human", true, null, Deck("premodern/goblins")), new SeatSetup("Bot", false, new BotSpec("heuristic"), Deck("premodern/white-weenie"))], Seed: 23);
        var sink = new ScriptedHuman(5, stopAfter: 10);
        var match = new Match(setup, corpus.Catalog, corpus.Settings, sink, "test");
        match.Start();
        Assert.True(sink.Paused.Wait(TimeSpan.FromMinutes(2)));
        // Nothing while it's played: it would be looking at one's library.
        Assert.Empty(match.NextCards(0));
        var (view, _, lines) = match.Snapshot(0);
        Assert.Equal(view.Viewer == 0 ? "You play first" : "Bot plays first", lines[0].Text);
        Assert.Equal(view.Viewer == 0, lines.First(x => x.Text.StartsWith("Turn 1:")).Text == "Turn 1: Human");
        match.Concede(0);
        Assert.True(sink.Done.Wait(TimeSpan.FromMinutes(1)));
        var next = match.NextCards(0);
        Assert.Equal(match.PlayerView(0).Players.Single(x => x.Id == match.PlayerView(0).Viewer).LibraryCount, next.Count);
        Assert.All(next, x => Assert.False(x.Hidden || string.IsNullOrEmpty(x.Name)));
    }

    // Open to the local network: the assistant, the playtest runs and the tools run agents as this computer's user, and answer no other machine.
    [Theory]
    [InlineData("POST", "/mcp", true), InlineData("GET", "/mcp", true), InlineData("POST", "/MCP/", true)]
    [InlineData("POST", "/api/playtest/runs", true), InlineData("GET", "/api/playtest/runs", false), InlineData("POST", "/api/matches/abc/playtest/0", true), InlineData("DELETE", "/api/playtest/orchestrator/x", true)]
    [InlineData("POST", "/api/matches", false), InlineData("GET", "/", false), InlineData("POST", "/hubs/duel/negotiate", false), InlineData("PUT", "/api/mydecks/abc", false)]
    public void What_runs_agents_is_for_this_computer_only(string method, string path, bool guarded) => Assert.Equal(guarded, HereOnly.Guards(method, path));

    [Theory]
    [InlineData("127.0.0.1", "127.0.0.1", true), InlineData("::1", "::1", true), InlineData("::ffff:127.0.0.1", "::ffff:127.0.0.1", true)]
    [InlineData("::ffff:192.168.1.20", "192.168.1.20", true), InlineData("::ffff:192.168.1.31", "::ffff:192.168.1.20", false), InlineData("fe80::1", "fe80::2", false)]
    public void A_connection_is_from_here_or_not(string remote, string local, bool here) =>
        Assert.Equal(here, HereOnly.IsHere(System.Net.IPAddress.Parse(remote), System.Net.IPAddress.Parse(local)));

    // The user's report: a new game hung on "Waiting for Search". The bot kept its hand while the screen was being sent where the game was.
    [Fact]
    public async Task A_prompt_that_comes_while_a_screen_joins_isnt_lost()
    {
        PromptView pending = null, shown = null;
        var asked = new PromptView(1, 0, "mulligan", "Keep this opening hand?");
        await MTGDuel.Server.Hubs.DuelHub.CatchUp(() => (null, pending, []), (what, sent, _) =>
        {
            if (what == "prompt" && pending is null)
                shown = pending = asked;  // The game asks, and its prompt is there before this older one.
            if (what == "prompt")
                shown = (PromptView)sent;
            return Task.CompletedTask;
        });
        Assert.Same(asked, shown);
    }

    [Fact]
    public void A_match_is_over_when_nobody_has_been_at_it_for_a_while()
    {
        var presence = new MatchPresence();
        var start = new DateTime(2026, 12, 24, 5, 0, 0, DateTimeKind.Utc);
        DateTime At(int minutes) => start.AddMinutes(minutes);
        bool Over(string match, int minutes, bool agent = false, int active = 0) => presence.Abandoned(match, agent, At(active), At(minutes));
        presence.Began("m", start);
        Assert.False(Over("m", 9));
        Assert.True(Over("m", 11));  // never joined
        presence.Joined("tab", "m");
        Assert.True(presence.Here("m"));
        Assert.False(Over("m", 600));  // thinking
        presence.Joined("other", "m");
        presence.Left("tab", null, At(600));
        Assert.False(Over("m", 900));  // still open in another tab
        presence.Left("other", "m", At(900));
        Assert.True(presence.JustLeft("m", At(905)));
        Assert.False(Over("m", 905));
        presence.Joined("reloaded", "m");
        Assert.False(Over("m", 2000));
        presence.Left("reloaded", null, At(2000));
        Assert.True(Over("m", 2011));
        Assert.False(presence.JustLeft("m", At(2011)));
        // An agent's match has no connection: over after an hour without a decision.
        Assert.False(Over("m", 2050, agent: true, active: 2000));
        Assert.True(Over("m", 2061, agent: true, active: 2000));
    }

    [Fact]
    public void A_match_resumed_after_a_restart_replays_to_the_decision_it_was_waiting_on()
    {
        var (record, waiting, board, store) = PlayedPartway(10);
        Assert.NotNull(record.CurrentLog);
        Assert.Equal(17, record.Setup.Seed);

        var sink = new ScriptedHuman(5, stopAfter: 0);
        var resumed = new Match(record.Setup, corpus.Catalog, corpus.Settings, sink, "test", store: store, resume: record);
        Assert.Equal(record.Id, resumed.Id);
        resumed.Start();
        Assert.True(sink.Paused.Wait(TimeSpan.FromMinutes(2)), "the resumed game never asked the human");
        Assert.Equal(waiting.Kind, sink.Waiting.Kind);
        Assert.Equal(waiting.Text, sink.Waiting.Text);
        Assert.Equal(board, Board(resumed.Snapshot(0).View));
        Assert.Contains(sink.Lines, x => x.Text?.StartsWith("Resumed after a server restart: all ", StringComparison.Ordinal) == true);
        // Saved again as it goes on, under the same id and log.
        var saved = Assert.Single(store.All(), x => x.Id == record.Id);
        Assert.Equal(record.CurrentLog, saved.CurrentLog);
        resumed.Close();
        Assert.True(sink.Done.Wait(TimeSpan.FromMinutes(1)));
    }

    [Fact]
    public void A_resumed_game_the_engine_no_longer_plays_the_same_goes_on_from_where_they_part()
    {
        var (record, _, _, store) = PlayedPartway(10);
        // An engine change, as the log sees it: the tenth decision was a question the engine no longer asks.
        var lines = File.ReadAllLines(record.CurrentLog).ToList();
        var decisions = lines.Select((l, i) => (l, i)).Where(x => x.l.Contains("\"type\":\"decision\"")).ToList();
        var (line, at) = decisions[9];
        var node = System.Text.Json.Nodes.JsonNode.Parse(line)!.AsObject();
        node["prompt"]!["kind"] = "changed";
        lines[at] = node.ToJsonString();
        File.WriteAllLines(record.CurrentLog, lines);

        var sink = new ScriptedHuman(5, stopAfter: 0);
        var resumed = new Match(record.Setup, corpus.Catalog, corpus.Settings, sink, "test", store: store, resume: record);
        resumed.Start();
        Assert.True(sink.Paused.Wait(TimeSpan.FromMinutes(2)), "the resumed game never asked the human");
        Assert.Contains(sink.Lines, x => x.Text?.StartsWith($"Resumed after a server restart: 9 of {decisions.Count} decisions replayed.", StringComparison.Ordinal) == true);
        resumed.Close();
        Assert.True(sink.Done.Wait(TimeSpan.FromMinutes(1)));
    }

    [Fact]
    public void A_saved_game_is_told_for_the_auditor_and_a_cut_off_log_still_replays()
    {
        var sink = new ScriptedHuman(3);
        var setup = new MatchSetup([new SeatSetup("Human", true, null, Deck("premodern/goblins")), new SeatSetup("Bot", false, new BotSpec("heuristic"), Deck("premodern/white-weenie"))], Seed: 11);
        new Match(setup, corpus.Catalog, corpus.Settings, sink, "test").Start();
        Assert.True(sink.Done.Wait(TimeSpan.FromMinutes(3)), "the match didn't finish");
        var game = Assert.Single(sink.Statuses.Last().Games);
        var cards = new MTGDuel.Server.Cards.CardCatalog(Path.Combine(Path.GetTempPath(), "no-assets-here"));

        var digest = MTGDuel.Server.Audit.GameDigest.Build(game.LogPath, corpus.Catalog, cards);
        output.WriteLine(digest.Text[..Math.Min(3000, digest.Text.Length)]);
        Assert.Null(digest.Diverged);
        Assert.Equal(digest.Decisions, digest.Replayed);
        Assert.Contains("CARDS (printed text)", digest.Text);
        Assert.Contains("TURN 2: ", digest.Text);
        // Each resolution, then what it changed; players by name, never "You".
        Assert.Contains(">> RESOLVING Spell from ", digest.Text);
        Assert.Contains("entered: ", digest.Text);
        Assert.DoesNotContain("] You ", digest.Text);

        // A log whose server stopped mid-write: the cut-off last line is passed over.
        var cut = Path.Combine(Path.GetTempPath(), $"cut-{Guid.NewGuid():N}.jsonl");
        var text = File.ReadAllText(game.LogPath).TrimEnd();
        File.WriteAllText(cut, text[..^20]);
        try
        {
            var partial = MTGDuel.Server.Audit.GameDigest.Build(cut, corpus.Catalog, cards);
            Assert.True(partial.Replayed > 10);
            // A broken line anywhere else still fails.
            var lines = File.ReadAllLines(game.LogPath);
            lines[3] = lines[3][..^5];
            File.WriteAllLines(cut, lines);
            Assert.ThrowsAny<System.Text.Json.JsonException>(() => GameReplay.Read(cut));
        }
        finally
        {
            File.Delete(cut);
        }
    }

    [Fact]
    public void Lands_tapped_by_hand_pay_for_the_next_spell_and_replay()
    {
        var sink = new ScriptedHuman(4, tapFirst: true);
        var setup = new MatchSetup([new SeatSetup("Human", true, null, Deck("premodern/goblins")), new SeatSetup("Bot", false, new BotSpec("heuristic"), Deck("premodern/white-weenie"))], Seed: 12);
        var match = new Match(setup, corpus.Catalog, corpus.Settings, sink, "test");
        match.Start();
        Assert.True(sink.Done.Wait(TimeSpan.FromMinutes(3)), "the match didn't finish");
        var game = Assert.Single(sink.Statuses.Last().Games);
        output.WriteLine($"{sink.CastFromPool} casts after tapping by hand; won by seat {game.WinnerSeat} on turn {game.Turns}");
        Assert.True(sink.CastFromPool > 0);
        var lines = File.ReadAllLines(game.LogPath).Select(x => JsonNode.Parse(x)!).ToList();
        // A tap by hand puts mana in the pool, and the spell cast next spends it.
        var events = lines.Where(x => (string)x["type"] == "events").SelectMany(x => x["events"]!.AsArray()).Select(x => (string)x!["$type"]).ToList();
        Assert.Contains("ManaAdded", events);
        Assert.Contains("ManaPaid", events);
        var replay = GameReplay.Read(game.LogPath);
        var replayed = replay.Run(corpus.Catalog);
        Assert.Equal((int)replay.End["turns"], replayed.State.Turn);
        Assert.Equal((int?)replay.End["winner"], replayed.State.Winner?.Value);
    }

    [Fact]
    public void A_searching_bot_game_replays_exactly()
    {
        var sink = new ScriptedHuman(5);
        var setup = new MatchSetup([new SeatSetup("Search", false, new BotSpec("search", new() { ["rollouts"] = "4", ["closedeals"] = "1", ["closeseconds"] = "0.5" }), Deck("premodern/mono-black-aggro")),
            new SeatSetup("Heuristic", false, new BotSpec("heuristic"), Deck("premodern/elves"))], Seed: 21);
        var match = new Match(setup, corpus.Catalog, corpus.Settings, sink, "test");
        match.Start();
        Assert.True(sink.Done.Wait(TimeSpan.FromMinutes(5)), "the match didn't finish");
        var game = Assert.Single(sink.Statuses.Last().Games);
        output.WriteLine($"won by seat {game.WinnerSeat} ({game.Reason}) on turn {game.Turns}");
        var replay = GameReplay.Read(game.LogPath);
        var lines = File.ReadAllLines(game.LogPath).Select(x => JsonNode.Parse(x)!).ToList();
        Assert.Contains(lines, x => (string)x["type"] == "decision" && x["observation"] is not null);
        var replayed = replay.Run(corpus.Catalog);
        Assert.Equal((int)replay.End["turns"], replayed.State.Turn);
        Assert.Equal((int?)replay.End["winner"], replayed.State.Winner?.Value);
    }

    // Batch 1003 / 1010: a playtest match resumed after a restart had lost its playtester, so the duel tool showed the whole
    // game (the bot's hand and library by name). The playtest seat is kept with the match.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_playtest_seat_is_kept_when_a_match_is_resumed(bool playtested)
    {
        var store = new MatchStore(corpus.Settings.MatchesFolder);
        var sink = new ScriptedHuman(5, stopAfter: 3);
        var setup = new MatchSetup([new SeatSetup("Human", true, null, Deck("premodern/goblins")), new SeatSetup("Bot", false, new BotSpec("heuristic"), Deck("premodern/white-weenie"))], Seed: 17, Debug: true);
        var match = new Match(setup, corpus.Catalog, corpus.Settings, sink, "test", store: store);
        match.Start();
        WaitHandle.WaitAny([sink.Paused.WaitHandle, sink.Done.WaitHandle], TimeSpan.FromMinutes(2));
        if (playtested)
            match.MarkPlaytested(0, true);
        match.FlushLog();
        var record = Assert.Single(store.All(), x => x.Id == match.Id);
        match.Close();
        Assert.True(sink.Done.Wait(TimeSpan.FromMinutes(1)));
        var resumed = new Match(record.Setup, corpus.Catalog, corpus.Settings, new ScriptedHuman(5, stopAfter: 0), "test", store: store, resume: record);
        // Negative case: a match never playtested isn't taken for one.
        Assert.Equal(playtested, resumed.Playtested(0));
        Assert.False(resumed.Playtested(1));
    }

    // Batch 1015: the game's first save and the playtest seat's came together and shared the one temporary file; the move
    // failed "access denied" and match 7c73d8ff68 was in error before its first move.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Saves_of_one_match_at_once_all_succeed(bool together)
    {
        var folder = Path.Combine(Path.GetTempPath(), "match-saves-" + Guid.NewGuid().ToString("N"));
        try
        {
            var stores = new[] { new MatchStore(folder), new MatchStore(folder) };
            var record = new MatchRecord("racing0001", new MatchSetup([], Seed: 1), [], [], [], new string('x', 200_000), DateTime.UtcNow);
            // Negative case: saves one after another were never at risk.
            var failures = 0;
            if (together)
                Parallel.For(0, 64, new ParallelOptions { MaxDegreeOfParallelism = 16 }, i =>
                {
                    try { stores[i % 2].Save(record); }
                    catch (Exception) { Interlocked.Increment(ref failures); }
                });
            else
                for (var i = 0; i < 8; i++)
                    stores[i % 2].Save(record);
            Assert.Equal(0, failures);
            Assert.Single(stores[0].All(), x => x.Id == "racing0001");
        }
        finally
        {
            try { Directory.Delete(folder, true); } catch (IOException) { }
        }
    }

    // Batch 1024: an audit digest replayed attacks at a planeswalker as attacks at its controller: the log kept no attack targets.
    [Fact]
    public void Recorded_response_keeps_what_each_attacker_attacks()
    {
        var response = new MTGEngine.Core.DecisionResponse(Attacks: [(new MTGEngine.Core.ObjectId(7), MTGEngine.Core.TargetRef.Of(new MTGEngine.Core.ObjectId(12))), (new MTGEngine.Core.ObjectId(8), MTGEngine.Core.TargetRef.Of(new MTGEngine.Core.PlayerId(1)))]);
        var json = System.Text.Json.JsonSerializer.Serialize(RecordedResponse.From(response), EventJson.Options);
        var back = System.Text.Json.JsonSerializer.Deserialize<RecordedResponse>(json, EventJson.Options).ToResponse();

        Assert.Equal(response.Attacks, back.Attacks);
    }
}
