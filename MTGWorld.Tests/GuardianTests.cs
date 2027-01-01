using Dapper;
using Microsoft.Extensions.DependencyInjection;
using MTGDuel.Server;
using MTGDuel.Server.Hubs;
using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

/// <summary>The fourteen who hold the passes and the keeps, and the sets, which come out for the stir one makes.</summary>
[Collection(WithCards.Name)]
public sealed class GuardianTests : IDisposable
{
    readonly Cards _cards;
    readonly List<int> _begun = [];
    readonly MatchRegistry _matches;
    readonly GuardianModule _module;
    readonly string _folder = Path.Combine(Path.GetTempPath(), "mtgworld-guardians", Guid.NewGuid().ToString("N"));

    public GuardianTests(Cards cards)
    {
        _cards = cards;
        _matches = new MatchRegistry(new(cards.Decks), new DuelSettings { MatchesFolder = Path.Combine(_folder, "matches"), LogsFolder = Path.Combine(_folder, "games"), BotActionDelayMs = 0 }, new NoHub(), new EngineInfo("test"), null);
        _module = ActivatorUtilities.CreateInstance<GuardianModule>(cards.Services, new Duels(cards.Game, cards.Store, _matches));
    }

    public void Dispose()
    {
        foreach (var match in _matches.All.ToList())
            _matches.Discard(match.Id);
        foreach (var id in _begun)
            _cards.Store.End(id);
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, true);
    }

    int Begin()
    {
        var x = _cards.Begin(4, 7);
        _begun.Add(x.Id);
        return x.Id;
    }

    Calendar Sets => _cards.Services.GetRequiredService<Calendar>();
    GuardiansPart Part(int player) => (GuardiansPart)_module.View(player);

    /// <summary>A duel won, as the ledger is told of it.</summary>
    void Won(int player, string rival, string place = null) => _cards.Store.Together(w =>
    {
        w.Deed(player, "duel", rival, 1, new { won = true, turns = 9, strength = 5, foe = rival, place, kind = Balance.Guardian });
        return true;
    });

    void Release(int player, int sets)
    {
        for (var i = 0; i < sets; i++)
            _cards.Game.Release(player);
    }

    [Fact]
    public void At_every_time_each_deck_is_forty_cards_the_engine_plays_and_all_of_them_out()
    {
        Assert.Equal(14, Guardians.All.Select(x => x.Key).Distinct().Count());
        for (var released = 0; released <= 15; released++)
            foreach (var x in Guardians.All.Concat(Guardians.Lodgers))
            {
                var deck = _module.Guardians.Fitted(x, released).Deck;
                Assert.Equal(40, deck.Sum(c => c.Count));
                Assert.All(deck, c => Assert.True(Starters.IsFree(c.Name) || (c.Count is > 0 and <= 4 && _cards.Calendar.IsOut(c.Name, released)), $"{x.Key} {released}: {c.Name}"));
                Assert.True(deck.Sum(c => _cards.Pool.Card(c.Name).Types.Contains("Land") ? c.Count : 0) is >= 14 and <= 21, $"{x.Key} {released}");
                Assert.Empty(_cards.Pool.Problems(deck, []));
                var ahead = Guardians.At(x, released).Ahead;
                Assert.All([.. ahead.Play ?? [], .. ahead.House is null ? Array.Empty<string>() : [ahead.House]], c => Assert.NotNull(_cards.Decks.Definition(c)));
            }
    }

    [Fact]
    public void Which_deck_it_is_goes_by_the_sets_that_are_out()
    {
        Assert.Equal([0, 0, 1, 1, 2, 2], new[] { 0, 3, 4, 8, 9, 29 }.Select(Guardians.Stage));
        Assert.Equal((150, 400, 400), (GuardianModule.Coins(0), GuardianModule.Coins(13), GuardianModule.Coins(20)));
    }

    [Fact]
    public void One_sits_down_as_what_they_are_whatever_the_page_says_and_loses_a_card_and_no_more()
    {
        var x = Begin();
        var before = _module.Meet(x, "quibble");
        Assert.Equal((0, "Please Take a Number", 150, false), (before.Stage, before.DeckName, before.Coins, before.Beaten));
        var duel = _module.Begin(x, "quibble", "The Upper Pass");
        Assert.Equal(("Ferdinand Quibble", "Please Take a Number", 20, 16, 1), (duel.Foe, duel.DeckName, duel.You.Life, duel.Them.Life, duel.Them.Cards));
        Assert.Equal((before.Them.Life, before.Them.Cards), (duel.Them.Life, duel.Them.Cards));
        Assert.Contains(duel.Theirs, _module.Guardians.Fitted(Guardians.Of("quibble"), 0).Deck.Select(c => c.Name));
        Assert.Throws<RefusedException>(() => _module.Begin(x, "nobody", null));
        for (var i = 0; i < 3000 && _matches.Get(duel.Match).Snapshot(0).Prompt is null; i++)
            Thread.Sleep(10);
        _matches.Get(duel.Match).Concede(0);
        for (var i = 0; i < 3000 && _cards.Store.Ante(x, duel.Id).Won is null; i++)
            Thread.Sleep(10);
        Assert.False(_cards.Store.Ante(x, duel.Id).Won);
        Assert.Empty(Part(x).Beaten);
        Assert.Equal(0, _cards.Store.Released(x));
        // One may try again.
        Assert.False(_module.Meet(x, "quibble").Beaten);
    }

    void Did(int player, string kind, string subject, object detail = null) => _cards.Store.Together(w =>
    {
        w.Deed(player, kind, subject, 1, detail);
        return true;
    });

    int Released(int player) => _cards.Store.Released(player);
    int Have(int player) => Part(player).Goal.Have;
    StirView Way(int player, string what) => Part(player).Goal.Ways.Single(x => x.What == what);
    int Packs(int player, string set) => _cards.Store.Together(w => w.Scalar<int>("select count(*) from WorldPack where PlayerId = @player and SetCode = @set and Opened is null", new { player, set }));

    [Fact]
    public void Beaten_they_bring_the_next_set_nearer_and_there_are_coins_a_pack_and_a_card_to_choose_and_all_of_it_once()
    {
        var x = Begin();
        var (coins, before) = (_cards.Game.Open(x).Coins, Have(x));
        Won(x, "guardian/quibble", "The Upper Pass");
        Won(x, "guardian/quibble");
        var part = Part(x);
        var beaten = Assert.Single(part.Beaten);
        Assert.Equal(("quibble", (int?)null, 150, null), (beaten.Key, beaten.Set, beaten.Coins, beaten.Chosen));
        Assert.Equal((0, before + 50, coins + 150), (Released(x), Have(x), _cards.Game.Open(x).Coins));
        Assert.Equal((GuardianModule.Packs, 0), (Packs(x, "lea"), Packs(x, "arn")));
        Assert.Equal(1, _cards.Ledger.Count(x, "guardian"));
        Assert.Equal(3, beaten.Offer.Distinct().Count());
        Assert.All(beaten.Offer, c => Assert.True(!Starters.IsFree(c) && _cards.Calendar.IsOut(c, 0)));
        Assert.Throws<RefusedException>(() => _module.Choose(x, "quibble", "Black Lotus"));
        Assert.Throws<RefusedException>(() => _module.Choose(x, "nana", beaten.Offer[0]));
        int Has() => _cards.Game.Open(x).Cards.FirstOrDefault(c => c.Name == beaten.Offer[1])?.Count ?? 0;
        var had = Has();
        _module.Choose(x, "quibble", beaten.Offer[1]);
        Assert.Equal(had + 1, Has());
        Assert.Throws<RefusedException>(() => _module.Choose(x, "quibble", beaten.Offer[2]));
        Assert.Equal(beaten.Offer[1], Part(x).Beaten[0].Chosen);
        Assert.Throws<RefusedException>(() => _module.Begin(x, "quibble", null));
    }

    [Fact]
    public void A_second_guardian_brings_the_set_out_with_a_pack_of_it_and_what_was_too_much_goes_over()
    {
        var x = Begin();
        var cards = Way(x, "cards").Made;
        Won(x, "guardian/quibble");
        for (var n = 0; n < 6; n++)
            Did(x, "bounty", "Somewhere");
        Assert.Equal((0, cards + 80), (Released(x), Have(x)));
        Won(x, "guardian/nana");
        var part = Part(x);
        // One pack for them and one for the set.
        Assert.Equal((1, (int?)1, 2), (Released(x), part.Beaten.Single(b => b.Key == "nana").Set, Packs(x, "arn")));
        Assert.Equal(("arabian", 3), (part.News.Key, part.News.Cards.Distinct().Count()));
        Assert.All(part.News.Cards, c => Assert.Equal(1, _cards.Calendar.FirstSet(c).Index));
        Assert.Equal((Stir.Over, Stir.Over, "Antiquities"), (part.Goal.Have, part.Goal.Left, part.Goal.Next));
    }

    [Fact]
    public void No_one_thing_alone_is_enough_but_guardians_and_a_mix_is()
    {
        var x = Begin();
        var cards = Way(x, "cards").Made;
        // Alpha has thirty kinds, but five of them are as good as all; and the same one over again is nothing new.
        foreach (var r in Rivals.All.Take(12))
            Won(x, r.Name);
        Won(x, Rivals.All[0].Name);
        Assert.Equal((0, cards + 40, 12), (Released(x), Have(x), Way(x, "own").Times));
        for (var n = 0; n < 9; n++)
            Did(x, "bounty", "Somewhere");
        Assert.Equal((0, cards + 70), (Released(x), Have(x)));
        // A tournament that wasn't won is nothing; and a castle isn't a dungeon.
        Did(x, "draft", "alpha", new { place = 2 });
        Did(x, "dungeon", "crypt", new { place = "castle/9", castle = true });
        Assert.Equal((0, cards + 82, 1, 0), (Released(x), Have(x), Way(x, "castle").Times, Way(x, "dungeon").Times));
        Did(x, "dungeon", "crypt", new { place = "dungeon/3", castle = false });
        Did(x, "dungeon", "crypt", new { place = "dungeon/4", castle = false });
        Assert.Equal(1, Released(x));
        // What was done before doesn't count for the next.
        Assert.Equal(cards + 6, Have(x));
        Did(x, "draft", "arabian", new { place = 1 });
        Assert.Equal((40, 0), (Way(x, "draft").Made, Way(x, "tournament").Made));
        Did(x, "draft", "alpha", new { place = 1 });
        Assert.Equal((cards + 66, 20), (Have(x), Way(x, "tournament").Made));
        // Creatures of an older set are worth less than those of the latest.
        Won(x, Rivals.All[20].Name);
        Won(x, "Juz\u00e1m Djinn");
        Assert.Equal((3, 8), (Way(x, "kind").Made, Way(x, "own").Made));
    }

    [Fact]
    public void One_who_collects_gets_there_too()
    {
        var x = Begin();
        Release(x, 1);
        Assert.Equal(0, Have(x));
        var set = Sets.Sets[1];
        var all = set.Cards.SelectMany(c => c).ToList();
        foreach (var name in all.Take(all.Count / 2 + 1))
            _cards.Store.Together(w => w.Gain(x, new NewCopy(name, "found", null, "arn")));
        Assert.Equal((5, 30, 1), (Way(x, "cards").Times, Way(x, "cards").Made, Released(x)));
        // The same card again, or of another set, is nothing new.
        _cards.Store.Together(w => w.Gain(x, new NewCopy(all[0], "found", null, "arn")));
        Did(x, "prize", "page/alpha/3");
        Did(x, "prize", "page/arabian/1");
        Did(x, "prize", "clean/alpha/3");
        Did(x, "prize", "won/arabian/1");
        Assert.Equal((2, 34), (Way(x, "page").Times, Have(x)));
        foreach (var name in all)
            _cards.Store.Together(w => w.Gain(x, new NewCopy(name, "found", null, "arn")));
        Did(x, "prize", "set/arabian");
        Did(x, "prize", "set/alpha");
        // The set 60, two pages 4 and two whole sets 60 are 124.
        Assert.Equal((2, 24), (Released(x), Have(x)));
        var tally = _cards.Store.Together(w => Collected.Of(w, x, Sets));
        Assert.Equal((3, all.Count, all.Count), (tally.Count, tally[1].Have.Sum(), tally[1].Of.Sum()));
        Assert.InRange(tally[1].Four, 25, 45);
    }

    [Fact]
    public void Once_every_set_is_out_there_is_nothing_to_wait_for()
    {
        var x = Begin();
        var last = Sets.Sets.Count - 1;
        Release(x, last);
        Assert.Null(Part(x).Goal);
        Won(x, "guardian/quibble");
        Assert.Equal((last, 1), (Released(x), Packs(x, Calendar.Last)));
    }

    [Fact]
    public void What_brings_a_set_is_told_in_the_client_in_the_same_words()
    {
        var there = File.ReadAllText(Path.Combine(Root(), "MTGWorld.Client", "src", "books", "stir.ts"));
        Assert.Equal(Stir.Ways.Select(w => w.What).Order(), System.Text.RegularExpressions.Regex.Matches(there, "^  (\\w+): \\[", System.Text.RegularExpressions.RegexOptions.Multiline).Select(m => m.Groups[1].Value).Order());
    }

    static string Root()
    {
        var at = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(at, "MTGWorld.Client")))
            at = Path.GetDirectoryName(at);
        return at;
    }
}
