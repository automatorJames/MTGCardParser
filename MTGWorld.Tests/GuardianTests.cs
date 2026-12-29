using Dapper;
using Microsoft.Extensions.DependencyInjection;
using MTGDuel.Server;
using MTGDuel.Server.Hubs;
using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

/// <summary>The fourteen who hold the passes and the keeps, and the sets that come out as they fall.</summary>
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
        var x = _cards.Game.Begin(4, 7);
        _begun.Add(x.Id);
        return x.Id;
    }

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
            foreach (var x in Guardians.All)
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

    [Fact]
    public void Beaten_a_set_comes_out_there_are_coins_and_a_card_to_choose_and_all_of_it_once()
    {
        var x = Begin();
        var coins = _cards.Game.Open(x).Coins;
        Won(x, "guardian/quibble", "The Upper Pass");
        Won(x, "guardian/quibble");
        var part = Part(x);
        var beaten = Assert.Single(part.Beaten);
        Assert.Equal(("quibble", (int?)1, 150, null), (beaten.Key, beaten.Set, beaten.Coins, beaten.Chosen));
        Assert.Equal((1, coins + 150), (_cards.Store.Released(x), _cards.Game.Open(x).Coins));
        Assert.Equal(GuardianModule.Packs, _cards.Store.Together(w => w.Scalar<int>("select count(*) from WorldPack where PlayerId = @x and SetCode = 'arn' and Opened is null", new { x })));
        Assert.Equal(("arabian", 3), (part.News.Key, part.News.Cards.Distinct().Count()));
        Assert.All(part.News.Cards, c => Assert.Equal(1, _cards.Calendar.FirstSet(c).Index));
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
    public void All_fourteen_bring_it_to_Exodus()
    {
        var x = Begin();
        foreach (var g in Guardians.All)
        {
            Assert.Null(Part(x).Goal);
            Won(x, Guardians.Prefix + g.Key);
        }
        Assert.Equal((14, "exodus"), (_cards.Store.Released(x), Part(x).News.Key));
        Assert.Equal((0, 0, 25), (Part(x).Goal.Kinds, Part(x).Goal.Have, Part(x).Goal.Of));
    }

    [Fact]
    public void After_Exodus_a_set_comes_out_for_twenty_five_kinds_and_for_a_tournament()
    {
        var x = Begin();
        void Tournament(int place) => _cards.Store.Together(w =>
        {
            w.Deed(x, "draft", "lea", 1, new { town = "Here", place, won = 3, lost = 0 });
            return true;
        });
        // One won before then counts for nothing later.
        Tournament(1);
        Release(x, 14);
        var kinds = Rivals.All.Take(26).Select(r => r.Name).ToList();
        foreach (var name in kinds.Take(24))
            Won(x, name);
        Won(x, kinds[0]);
        Tournament(2);
        Assert.Equal(14, _cards.Store.Released(x));
        Won(x, kinds[24]);
        Assert.Equal(15, _cards.Store.Released(x));
        Won(x, kinds[25]);
        Assert.Equal(15, _cards.Store.Released(x));
        Tournament(1);
        Assert.Equal((16, 26, 1), (_cards.Store.Released(x), Part(x).Goal.Kinds, Part(x).Goal.Have));
    }

    [Fact]
    public void After_Exodus_one_who_only_collects_gets_there_too()
    {
        var x = Begin();
        void Did(string kind, string subject) => _cards.Store.Together(w => { w.Deed(x, kind, subject); return true; });
        Did("prize", "set/alpha");
        Release(x, 14);
        Assert.Equal(0, Part(x).Goal.Have);
        for (var n = 1; n <= 4; n++)
            Did("prize", $"page/exodus/{n}");
        Did("prize", "won/exodus/1");
        // A clean page is no news, as every one out of packs is.
        Did("prize", "clean/exodus/1");
        Did("prize", "commons/exodus");
        Did("bounty", "Somewhere");
        Assert.Equal((14, 19), (_cards.Store.Released(x), Part(x).Goal.Have));
        Did("dungeon", "crypt");
        Did("bounty", "Somewhere");
        Assert.Equal((15, 0), (_cards.Store.Released(x), Part(x).Goal.Have));
        Did("prize", "set/exodus");
        Assert.Equal(16, _cards.Store.Released(x));
    }
}
