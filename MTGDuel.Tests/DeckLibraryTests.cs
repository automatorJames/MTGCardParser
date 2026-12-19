using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using MTGDuel.Server.Bots;
using MTGDuel.Server.Cards;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Logs;
using MTGDuel.Server.Play;
using MTGDuel.Server.Views;
using Xunit;
using Xunit.Abstractions;

namespace MTGDuel.Tests;

/// <summary>
/// The deck builder's server side against the real corpus: names read loosely, the card pool and its copy limits,
/// saved decks (and playing them), and a bug report filed in the middle of a debug game.
/// </summary>
public sealed class DeckLibraryTests(Corpus corpus, ITestOutputHelper output) : IClassFixture<Corpus>
{
    CardPool Pool() => new(corpus.Catalog, new CardCatalog(corpus.Settings.AssetsRoot));

    UserDecks Mine(out string folder)
    {
        folder = Path.Combine(Path.GetTempPath(), "MTGDuelTests", "decks-" + Guid.NewGuid().ToString("N"));
        return new UserDecks(folder, Pool());
    }

    [Theory]
    [InlineData("lightning bolt", "Lightning Bolt")]
    [InlineData("LIGHTNING BOLT", "Lightning Bolt")]
    [InlineData("Jotun Grunt", "Jötun Grunt")]
    [InlineData("Fire/Ice", "Fire // Ice")]
    [InlineData("Fire // Ice", "Fire // Ice")]
    [InlineData("fire", "Fire // Ice")]
    [InlineData("Yawgmoths Will", "Yawgmoth's Will")]
    [InlineData("Jace the Mind Sculptor", "Jace, the Mind Sculptor")]
    [InlineData("Gaea’s Cradle", "Gaea's Cradle")]
    public void Names_resolve_loosely(string written, string name) => Assert.Equal(name, corpus.Catalog.Resolve(written));

    [Fact]
    public void Unknown_names_get_suggestions()
    {
        Assert.Contains("Lightning Bolt", corpus.Catalog.Suggest("Lightnig Bolt"));
        Assert.Contains("Counterspell", corpus.Catalog.Suggest("Counter spell"));
        Assert.Empty(corpus.Catalog.Suggest("zz"));
    }

    [Fact]
    public void A_messy_paste_reads_against_the_corpus()
    {
        var deck = corpus.Catalog.Read("Creatures\n• 4x Goblin Guide (ZEN) 126\n- Monastery Swiftspear x4\n\nSpells\n4 lightning bolt\n\nLands\n12 Mountain\n\nSideboard\n2 Smash to Smithereens\n1 Lightnig Helix");
        Assert.Equal(24, deck.Main.Sum(x => x.Count));
        Assert.Equal(2, deck.Sideboard.Sum(x => x.Count));
        var unknown = Assert.Single(deck.Unknown);
        Assert.True(unknown.Sideboard);
        Assert.Contains("Lightning Helix", unknown.Suggestions);
    }

    [Fact]
    public void Net_decks_still_read_as_before()
    {
        // Their files are "N Name" lines with a "Sideboard" line; the forgiving reader must leave them as they were.
        var decks = corpus.Catalog.NetDecks;
        output.WriteLine($"{decks.Count(x => x.Playable)} of {decks.Count} playable");
        Assert.All(decks, x => Assert.True(x.MainCount >= 40, $"{x.Id} has {x.MainCount} cards"));
        Assert.All(decks, x => Assert.True(x.Sideboard.Sum(e => e.Count) <= 15, $"{x.Id} has a {x.Sideboard.Sum(e => e.Count)}-card sideboard"));
    }

    [Fact]
    public void The_pool_holds_every_runnable_card_with_its_limit()
    {
        var pool = Pool().View();
        output.WriteLine($"{pool.Cards.Count} cards, {pool.Sets.Count} sets; {pool.Cards.Count(x => x.Scan is null)} without a scan");
        Assert.True(pool.Cards.Count > 25_000);
        Assert.Equal(corpus.Catalog.RunnableNames.Count(), pool.Cards.Count);
        var byName = pool.Cards.ToDictionary(x => x.Name);
        Assert.Equal(4, byName["Lightning Bolt"].Limit);
        Assert.Null(byName["Mountain"].Limit);
        Assert.Null(byName["Snow-Covered Island"].Limit);
        Assert.Contains("Instant", byName["Lightning Bolt"].Types);
        Assert.Equal(["R"], byName["Lightning Bolt"].Colors);
        Assert.Equal(1, byName["Lightning Bolt"].ManaValue);
        if (byName.TryGetValue("Relentless Rats", out var rats))
            Assert.Null(rats.Limit);
        if (byName.TryGetValue("Seven Dwarves", out var dwarves))
            Assert.Equal(7, dwarves.Limit);
        // The corpus's pinned exceptions (ante, subgames, dexterity) can't run, so aren't offered.
        Assert.DoesNotContain("Shahrazad", byName.Keys);
        Assert.DoesNotContain("Chaos Orb", byName.Keys);
    }

    [Fact]
    public void A_deck_all_of_one_set_is_told_its_set_and_a_mixed_one_isnt()
    {
        var pool = Pool();
        // Duskmourn cards and a basic land (reprinted in it): Duskmourn.
        Assert.Equal("dsk", pool.OneSet(["Broodspinner", "Overgrown Zealot", "Swamp"])?.Code);
        // A card from long before: no one set.
        Assert.Null(pool.OneSet(["Broodspinner", "Lightning Bolt"]));
        // An unknown card says nothing.
        Assert.Null(pool.OneSet(["Broodspinner", "No Such Card"]));
        // The deck's chosen printings settle a choice of several: basic lands alone are in nearly every set.
        var basics = pool.Card("Swamp")!.Sets;
        var later = basics[^1];
        Assert.Equal(later, pool.OneSet(["Swamp", "Island"], [later, later])?.Code);
        var mine = Mine(out _);
        var deck = mine.Save(null, new UserDeckInput("Duskmourn", [new("Broodspinner", 2), new("Swamp", 10)], [], ""));
        Assert.Equal("dsk", mine.Summary(deck).Set);
    }

    [Fact]
    public void The_net_decks_become_the_players_own_once_each_keeping_their_format()
    {
        var mine = Mine(out _);
        var added = mine.ImportNetDecks(corpus.Catalog);
        Assert.Equal(corpus.Catalog.NetDecks.Count, added);
        Assert.Equal(0, mine.ImportNetDecks(corpus.Catalog));
        var net = corpus.Catalog.NetDecks.First(x => x.Playable);
        var name = $"{char.ToUpperInvariant(net.Format[0])}{net.Format[1..]} {net.Archetype} {net.Id.Split('/')[^1]}";
        var deck = mine.Get(UserDecks.IdFor(name));
        Assert.NotNull(deck);
        Assert.Equal(net.Format, deck.Format);
        Assert.Contains(net.Id, deck.Notes);
        Assert.Equal(net.MainCount, deck.Main.Sum(x => x.Count));
        // Played, it's of its format (a searching bot guesses the opponent's deck from that format's lists).
        Assert.Equal(net.Format, mine.AsDeckList(deck.Id, corpus.Catalog)!.Format);
        // Saved again from the deck builder (which sends no format), it keeps it.
        var edited = mine.Save(deck.Id, new UserDeckInput(deck.Name, deck.Main, deck.Sideboard, deck.Notes));
        Assert.Equal(net.Format, edited.Format);
    }

    [Fact]
    public void Saved_decks_keep_their_cards_and_say_whats_wrong()
    {
        var mine = Mine(out var folder);
        var deck = mine.Save(null, new UserDeckInput("Burn & Co.", [new("Lightning Bolt", 3), new("Lightning Bolt", 2), new("Mountain", 30)], [new("Smash to Smithereens", 2)], "notes"));
        Assert.Equal("burn-co", deck.Id);
        Assert.True(File.Exists(Path.Combine(folder, "burn-co.json")));
        Assert.Equal(5, Assert.Single(deck.Main, x => x.Name == "Lightning Bolt").Count);
        Assert.Contains(mine.Problems(deck), x => x.Contains("Lightning Bolt") && x.Contains("at most 4"));
        Assert.False(mine.AsDeckList(deck.Id, corpus.Catalog).Playable);

        var fixedDeck = mine.Save(deck.Id, new UserDeckInput("Burn", [new("Lightning Bolt", 4), new("Mountain", 30)], [], ""));
        Assert.Empty(mine.Problems(fixedDeck));
        Assert.Null(mine.Get("burn-co"));
        Assert.Equal(deck.CreatedUtc, fixedDeck.CreatedUtc);
        var list = mine.AsDeckList("burn", corpus.Catalog);
        Assert.True(list.Playable);
        Assert.Equal("my/burn", list.Id);

        // Any size: a deck of one card is a deck.
        Assert.Empty(mine.Problems(mine.Save(null, new UserDeckInput("Tiny", [new("Mountain", 1)], [], ""))));
        Assert.Contains(mine.Problems(mine.Save(null, new UserDeckInput("Bad", [new("Not A Real Card", 1)], [], ""))), x => x.Contains("Not A Real Card"));
        Assert.Throws<ArgumentException>(() => mine.Save(null, new UserDeckInput("burn", [], [], "")));
        Assert.Equal(3, mine.All().Count);
        Assert.True(mine.Delete("tiny"));
        Assert.False(mine.Delete("../escape"));
    }

    [Fact]
    public void Saved_decks_are_tagged_custom_or_by_their_format_and_keep_tags_given()
    {
        var mine = Mine(out _);
        var built = mine.Save(null, new UserDeckInput("Built", [new("Mountain", 20)], [], ""));
        Assert.Equal(["custom"], built.Tags);
        Assert.Equal(["netdeck", "format:pauper", DeckTags.BotPlaytest], mine.Summary(built with { Tags = null, Format = "pauper" }).Tags);
        var tagged = mine.Save(null, new UserDeckInput("Tagged", [new("Mountain", 20)], [], "", Tags: ["Playtest", " singleton ", "playtest"]));
        Assert.Equal(["playtest", "singleton"], tagged.Tags);
        // Saved again from the deck builder (which sends no tags), it keeps them.
        Assert.Equal(["playtest", "singleton"], mine.Save(tagged.Id, new UserDeckInput("Tagged", [new("Mountain", 21)], [], "")).Tags);
    }

    [Fact]
    public void The_deck_list_is_kept_between_asks_and_follows_saves_and_deletes()
    {
        var mine = Mine(out _);
        mine.Save(null, new UserDeckInput("Kept", [new("Mountain", 20)], [], ""));
        var first = mine.All().Single();
        Assert.Same(first, mine.All().Single());
        mine.Save("kept", new UserDeckInput("Kept", [new("Mountain", 20), new("Lightning Bolt", 5)], [], ""));
        Assert.Contains(mine.All().Single().Problems, x => x.Contains("Lightning Bolt"));
        mine.Save(null, new UserDeckInput("Bots", [new("Mountain", 1)], [], "", Tags: [DeckTags.BotPlaytest]));
        Assert.Equal(["kept"], mine.All(bots: false).Select(x => x.Id));
        Assert.Equal(["bots", "kept"], mine.All().Select(x => x.Id).Order());
        Assert.Equal(["kept"], mine.All(bots: false).Select(x => x.Id));
        Assert.True(mine.Delete("kept"));
        Assert.Equal(["bots"], mine.All().Select(x => x.Id));
        Assert.Empty(mine.All(bots: false));
    }

    [Fact]
    public void Library_decks_are_found_by_tags_and_play_as_lib_ids()
    {
        var folder = Path.Combine(Path.GetTempPath(), "MTGDuelTests", "library-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(folder, "mtgjson"));
        File.WriteAllText(Path.Combine(folder, "mtgjson", "burn-theme.json"), """
            {"id": "burn-theme", "name": "Burn Theme", "main": [{"name": "Lightning Bolt", "count": 4, "printing": null}, {"name": "Mountain", "count": 36}],
             "sideboard": [], "notes": "", "format": null, "tags": ["precon", "year:1997"], "source": {"site": "mtgjson", "date": "1997-04-01"}, "commanders": [], "unknown": []}
            """);
        File.WriteAllText(Path.Combine(folder, "mtgjson", "odd.json"), """
            {"id": "odd", "name": "Odd", "main": [{"name": "Not A Real Card", "count": 1}, {"name": "Island", "count": 40}], "tags": ["precon", "commander", "singleton"], "unknown": ["Not A Real Card"]}
            """);
        File.WriteAllText(Path.Combine(folder, "mtgjson", "broken.json"), "{ not json");
        var library = new DeckLibrary(folder, Pool());

        Assert.Equal(["lib/mtgjson/burn-theme", "lib/mtgjson/odd"], library.Find(["precon"], [], false).Select(x => x.Id));
        Assert.Equal(["lib/mtgjson/burn-theme"], library.Find(["precon"], [], true).Select(x => x.Id));
        Assert.Equal(["lib/mtgjson/odd"], library.Find([], ["commander", "brawl"], false).Select(x => x.Id));
        Assert.Empty(library.Find(["precon", "year:2001"], [], false));
        Assert.Equal(2, library.TagCounts()["precon"]);
        var burn = library.Find(["year:1997"], [], false).Single();
        Assert.Equal(["R"], burn.Colors);
        Assert.Equal("1997-04-01", burn.Date);

        var list = library.AsDeckList("lib/mtgjson/burn-theme", corpus.Catalog);
        Assert.True(list.Playable);
        Assert.Equal(40, list.MainCount);
        Assert.False(library.AsDeckList("lib/mtgjson/odd", corpus.Catalog).Playable);
        Assert.Null(library.AsDeckList("lib/mtgjson/none", corpus.Catalog));
        Assert.Null(library.Get("lib/../escape"));
    }

    /// <summary>Plays as a cautious human: passes, attacks with nothing, keeps; files a bug report at a chosen prompt.</summary>
    sealed class ReportingHuman(int reportAt) : IMatchSink
    {
        public readonly ManualResetEventSlim Done = new();
        public readonly ConcurrentQueue<MatchStatus> Statuses = new();
        public BugReportSaved Report;
        public readonly List<string> Refused = [];
        int _prompts;

        public void View(Match match, int seat, SeatView view) { }
        public void Log(Match match, int seat, IReadOnlyList<LogLine> lines) { }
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
            if (++_prompts == reportAt)
            {
                // A report must say which of the three kinds it is; anything else is refused and saves nothing.
                foreach (var kind in new[] { null, "", "rules", "other", "crash" })
                {
                    try
                    {
                        match.ReportBug(seat, new BugReportInput("Wrong kind", "", kind, null));
                    }
                    catch (ArgumentException ex)
                    {
                        Refused.Add(ex.Message);
                    }
                }
                Report = match.ReportBug(seat, new BugReportInput("The bot's creature looks wrong", "Something odd.", "Engine", null));
            }
            var answer = prompt.Kind switch
            {
                "action" => new PromptAnswer(prompt.Seq, Index: prompt.Actions.FirstOrDefault(x => x.Kind == "land")?.Index ?? prompt.Actions.First(x => x.Kind == "pass").Index),
                "mulligan" => new PromptAnswer(prompt.Seq, Yes: true),
                "targets" or "bottom" => new PromptAnswer(prompt.Seq, Targets: prompt.Candidates.Take(prompt.Min).ToList()),
                "attackers" => new PromptAnswer(prompt.Seq, Objects: []),
                "blockers" => new PromptAnswer(prompt.Seq, Blocks: []),
                "number" => new PromptAnswer(prompt.Seq, Number: prompt.Min),
                _ => new PromptAnswer(prompt.Seq),
            };
            match.Human(seat).Answer(answer);
        }
    }

    [Fact]
    public void A_saved_deck_plays_and_a_debug_game_files_a_state_bound_report()
    {
        var mine = Mine(out _);
        mine.Save(null, new UserDeckInput("Small Burn", [new("Lightning Bolt", 4), new("Goblin Guide", 4), new("Mountain", 14)], [], ""));
        var settings = corpus.Settings;
        var sink = new ReportingHuman(reportAt: 12);
        var setup = new MatchSetup([new SeatSetup("Human", true, null, "my/small-burn"), new SeatSetup("Bot", false, new BotSpec("heuristic"), "my/small-burn")], Seed: 31, Debug: true);
        var match = new Match(setup, corpus.Catalog, settings, sink, "test", mine);
        match.Start();
        Assert.True(sink.Done.Wait(TimeSpan.FromMinutes(3)), "the match didn't finish");
        var status = sink.Statuses.Last();
        Assert.Equal("over", status.Phase);
        Assert.Null(status.Error);
        Assert.True(status.Debug);
        var game = Assert.Single(status.Games);
        output.WriteLine($"{game.Reason} on turn {game.Turns}");

        // The log keeps the whole state at each of the human's decisions.
        var decisions = File.ReadLines(game.LogPath).Select(x => JsonNode.Parse(x)!.AsObject()).Where(x => (string)x["type"] == "decision").ToList();
        Assert.Contains(decisions, x => x["state"] is not null && (bool)x["state"]!["revealAll"]!);
        Assert.DoesNotContain(decisions, x => x["state"] is not null && (int)x["seat"]! == 1);

        // The report: the player's words, the exact position, the whole state, and a copy of the log so far.
        Assert.NotNull(sink.Report);
        var reportPath = Path.Combine(settings.ReportsFolder, sink.Report.File);
        var report = JsonNode.Parse(File.ReadAllText(reportPath))!.AsObject();
        Assert.Equal("The bot's creature looks wrong", (string)report["title"]);
        Assert.Equal("engine", (string)report["category"]);
        Assert.Equal(5, sink.Refused.Count);
        Assert.All(sink.Refused, x => Assert.Contains("Engine bug, Bot play, Duel interface", x));
        Assert.Single(Directory.GetFiles(settings.ReportsFolder, "*.json"));
        var position = report["position"]!.AsObject();
        Assert.Equal(match.Id, (string)position["matchId"]);
        Assert.True((int)position["decisions"]! > 0);
        Assert.True((int)position["events"]! > 0);
        Assert.True((bool)report["state"]!["revealAll"]!);
        Assert.NotNull(report["seen"]);
        Assert.NotNull(report["prompt"]);
        Assert.Equal(game.LogPath.Split(Path.DirectorySeparatorChar).Last(), (string)position["log"]);
        var copy = Path.Combine(settings.ReportsFolder, sink.Report.LogCopy);
        var copied = File.ReadAllLines(copy);
        Assert.Equal((int)position["decisions"]!, copied.Count(x => x.Contains("\"type\":\"decision\"")));

        // Replaying the copied log's answers reaches the report's position: the same turn.
        var replay = GameReplay.Read(copy);
        Assert.Equal((int)position["decisions"]!, replay.Answers.Count);
        Assert.Equal((int)position["turn"]!, replay.Run(corpus.Catalog).State.Turn);
        Assert.Contains(BugReports.List(settings.ReportsFolder), x => x.File == sink.Report.File);

        // After the game is over, a report still saves, with the finished game's log.
        var after = match.ReportBug(0, new BugReportInput("Filed after the game", "", "bot", null));
        var afterReport = JsonNode.Parse(File.ReadAllText(Path.Combine(settings.ReportsFolder, after.File)))!.AsObject();
        Assert.Equal("bot", (string)afterReport["category"]);
        Assert.True(File.Exists(Path.Combine(settings.ReportsFolder, after.LogCopy)));
    }

    [Theory]
    [InlineData("engine", "engine")]
    [InlineData(" Bot ", "bot")]
    [InlineData("INTERFACE", "interface")]
    [InlineData("rules", null)]
    [InlineData("ui", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Report_kinds_are_exactly_engine_bot_and_interface(string given, string kind) => Assert.Equal(kind, BugReportKinds.Parse(given));
}
