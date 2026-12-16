using System.Collections.Concurrent;
using MTGDuel.Server.Bots;
using MTGDuel.Server.Cards;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Play;
using MTGDuel.Server.Views;
using Xunit;

namespace MTGDuel.Tests;

/// <summary>
/// Every printing of a card, for a deck's art: the index over the art catalog's versions, decklists naming printings,
/// saved decks keeping them, image files served (with the default art standing in), and a game showing them.
/// </summary>
public sealed class PrintingTests(Corpus corpus) : IClassFixture<Corpus>
{
    /// <summary>An assets folder with a small catalog: Lightning Bolt in three printings (one downloaded), Delver of Secrets two-faced, Mountain in two.</summary>
    static string Assets()
    {
        var root = Path.Combine(Path.GetTempPath(), "MTGDuelTests", "assets-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "art"));
        Directory.CreateDirectory(Path.Combine(root, "scans"));
        File.WriteAllText(Path.Combine(root, "catalog.json"), """
            {
              "Lightning Bolt": { "faces": [{ "name": "Lightning Bolt", "art": "art/orig.jpg", "scan": "scans/orig.jpg" }],
                "versions": [{ "id": "aaa", "set": "lea", "number": "161" }, { "id": "bbb", "set": "m10", "number": "146" },
                             { "id": "ccc", "set": "2xm", "number": "117", "flags": ["borderless", "full_art"] }] },
              "Delver of Secrets": { "faces": [{ "name": "Delver of Secrets", "art": "art/d.jpg", "scan": "scans/d.jpg" },
                                               { "name": "Insectile Aberration", "art": "art/d-b.jpg", "scan": "scans/d-b.jpg" }],
                "versions": [{ "id": "ddd", "set": "isd", "number": "51" }] },
              "Mountain": { "faces": [{ "name": "Mountain", "art": "art/m.jpg", "scan": "scans/m.jpg" }],
                "versions": [{ "id": "mmm", "set": "lea", "number": "291" }, { "id": "nnn", "set": "zen", "number": "243a" }] }
            }
            """);
        foreach (var file in new[] { "scans/orig.jpg", "scans/bbb.jpg", "art/ddd-b.jpg", "scans/d.jpg", "art/d.jpg" })
            File.WriteAllText(Path.Combine(root, file), file);
        return root;
    }

    [Fact]
    public void A_card_lists_its_printings_oldest_first_and_compactly_with_their_kinds()
    {
        var printings = new Printings(Assets());
        Assert.Equal(["lea:161", "m10:146", "2xm:117"], printings.Of("lightning bolt").Select(x => x.Ref));
        Assert.Equal(["isd:51"], printings.Of("Insectile Aberration").Select(x => x.Ref));
        Assert.Empty(printings.Of("Shock"));
        var compact = printings.Compact(["Lightning Bolt", "Shock"]);
        Assert.Equal("lea:161 m10:146 2xm:117|borderless,full_art", compact["Lightning Bolt"]);
        Assert.False(compact.ContainsKey("Shock"));
    }

    [Theory]
    [InlineData("Lightning Bolt", "m10", "146", "m10:146")]
    [InlineData("Lightning Bolt", "lea", null, "lea:161")]
    [InlineData("Mountain", "zen", "243A", "zen:243a")]
    [InlineData("Lightning Bolt", "m10", "999", null)]
    [InlineData("Lightning Bolt", "zen", null, null)]
    [InlineData("Shock", "m10", "146", null)]
    [InlineData("Lightning Bolt", "", null, null)]
    public void A_printing_is_found_by_set_and_number_or_set_alone(string name, string set, string number, string found) =>
        Assert.Equal(found, new Printings(Assets()).Find(name, set, number));

    [Theory]
    [InlineData("m10:146", "m10:146")]
    [InlineData("M10:146", null)]
    [InlineData("zen:243a", null)]
    [InlineData("m10", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void A_deck_keeps_only_references_to_the_cards_own_printings(string printing, string kept) =>
        Assert.Equal(kept, new Printings(Assets()).Check("Lightning Bolt", printing));

    [Fact]
    public void Images_are_served_by_reference_with_the_default_art_while_one_isnt_downloaded()
    {
        var root = Assets();
        var printings = new Printings(root);
        string Rel(string path) => path is null ? null : Path.GetRelativePath(root, path).Replace('\\', '/');
        Assert.Equal("scans/bbb.jpg", Rel(printings.FileFor("m10:146", "scan", 0)));
        // Not downloaded yet: the card's default art.
        Assert.Equal("scans/orig.jpg", Rel(printings.FileFor("lea:161", "scan", 0)));
        Assert.Equal("art/orig.jpg", Rel(printings.FileFor("2xm:117", "art", 0)));
        // A back face: its own image, else the default's back.
        Assert.Equal("art/ddd-b.jpg", Rel(printings.FileFor("isd:51", "art", 1)));
        Assert.Equal("scans/d-b.jpg", Rel(printings.FileFor("isd:51", "scan", 1)));
        Assert.Null(printings.FileFor("isd:51", "png", 0));
        Assert.Null(printings.FileFor("zzz:1", "scan", 0));
        Assert.Null(printings.FileFor(null, "scan", 0));
    }

    [Fact]
    public void A_decklist_names_printings_as_arena_and_others_write_them()
    {
        var printings = new Printings(Assets());
        var text = """
            4 Lightning Bolt (M10) 146
            2 Lightning Bolt [LEA:161]
            10 Mountain (ZZZ) 1
            10 Mountain | ZEN | 243a

            Sideboard
            1 Lightning Bolt
            """;
        var parsed = DeckText.Parse(text, name => corpus.Catalog.Resolve(name), printing: printings.Find);
        var bolt = Assert.Single(parsed.Main, x => x.Name == "Lightning Bolt");
        // Lines for one card merge; the first printing named is kept.
        Assert.Equal((6, "m10:146"), (bolt.Count, bolt.Printing));
        // A printing the card doesn't have is passed over for the next one named.
        var mountain = parsed.Main.Single(x => x.Name == "Mountain");
        Assert.Equal((20, "zen:243a"), (mountain.Count, mountain.Printing));
        Assert.Null(Assert.Single(parsed.Sideboard).Printing);
        Assert.Empty(parsed.Unknown);
        // Without a printing finder, the same list reads as before.
        Assert.All(DeckText.Parse(text, name => corpus.Catalog.Resolve(name)).Main, x => Assert.Null(x.Printing));
    }

    [Fact]
    public void A_saved_deck_keeps_its_printings_and_a_game_shows_them_on_the_owners_cards()
    {
        var printings = new Printings(Assets());
        var folder = Path.Combine(Path.GetTempPath(), "MTGDuelTests", "decks-" + Guid.NewGuid().ToString("N"));
        var mine = new UserDecks(folder, new CardPool(corpus.Catalog, new CardCatalog(corpus.Settings.AssetsRoot)), printings);
        var saved = mine.Save(null, new UserDeckInput("Old Bolts",
            [new("Lightning Bolt", 4, "lea:161"), new("Mountain", 16, "zen:999")], [new("Lightning Bolt", 0, "m10:146")], ""));
        Assert.Equal("lea:161", saved.Main.Single(x => x.Name == "Lightning Bolt").Printing);
        // A reference to no printing of the card is dropped: the default art.
        Assert.Null(saved.Main.Single(x => x.Name == "Mountain").Printing);
        Assert.Equal("lea:161", mine.Get(saved.Id)!.Main.Single(x => x.Name == "Lightning Bolt").Printing);

        var sink = new Watcher();
        var setup = new MatchSetup([new SeatSetup("Human", true, null, "my/" + saved.Id), new SeatSetup("Bot", false, new BotSpec("heuristic"), "my/" + saved.Id)], Seed: 7);
        var match = new Match(setup, corpus.Catalog, corpus.Settings, sink, "test", mine);
        match.Start();
        Assert.True(sink.Done.Wait(TimeSpan.FromMinutes(3)), "the match didn't finish");
        var seen = sink.Objects.ToList();
        Assert.Contains(seen, x => x.CardName == "Lightning Bolt" && x.Printing == "lea:161");
        Assert.DoesNotContain(seen, x => x.CardName == "Lightning Bolt" && x.Printing != "lea:161");
        Assert.Contains(seen, x => x.CardName == "Mountain" && x.Printing is null);
    }

    [Fact]
    public void A_debug_match_plays_any_deck_and_a_normal_one_says_why_it_cant()
    {
        var folder = Path.Combine(Path.GetTempPath(), "MTGDuelTests", "decks-" + Guid.NewGuid().ToString("N"));
        var mine = new UserDecks(folder, new CardPool(corpus.Catalog, new CardCatalog(corpus.Settings.AssetsRoot)));
        // Over the copy limit, a card the engine can't run, and four cards in all.
        var saved = mine.Save(null, new UserDeckInput("Rule Breaker", [new("Lightning Bolt", 6), new("Shahrazad", 1), new("Mountain", 3)], [new("Shahrazad", 1)], ""));
        MatchSetup Setup(bool debug) => new([new SeatSetup("Human", true, null, "my/" + saved.Id), new SeatSetup("Bot", false, new BotSpec("heuristic"), "my/" + saved.Id)], Seed: 3, Debug: debug);

        var refused = Assert.Throws<ArgumentException>(() => new Match(Setup(false), corpus.Catalog, corpus.Settings, new Watcher(), "test", mine));
        Assert.Contains("Lightning Bolt: 6 copies (at most 4)", refused.Message);

        var sink = new Watcher();
        var match = new Match(Setup(true), corpus.Catalog, corpus.Settings, sink, "test", mine);
        match.Start();
        Assert.True(sink.Done.Wait(TimeSpan.FromMinutes(3)), "the match didn't finish");
        Assert.Null(sink.Error);
        var seat = match.Status().Seats[0];
        Assert.Equal([("Lightning Bolt", 6), ("Mountain", 3)], seat.Main.Select(x => (x.Name, x.Count)));
        Assert.Empty(seat.Sideboard);
        Assert.Contains(sink.Objects, x => x.CardName == "Lightning Bolt");
    }

    /// <summary>Passes, keeps, attacks with nothing, plays lands and casts nothing; collects every object it's shown.</summary>
    sealed class Watcher : IMatchSink
    {
        public readonly ManualResetEventSlim Done = new();
        public readonly ConcurrentBag<ObjectView> Objects = [];
        public string Error;

        public void View(Match match, int seat, SeatView view)
        {
            foreach (var x in view.Objects)
                Objects.Add(x);
        }

        public void Log(Match match, int seat, IReadOnlyList<LogLine> lines) { }

        public void Status(Match match, MatchStatus status)
        {
            Error ??= status.Error;
            if (status.Phase is "over" or "error")
                Done.Set();
        }

        public void Prompt(Match match, int seat, PromptView prompt)
        {
            if (prompt is null)
                return;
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
}
