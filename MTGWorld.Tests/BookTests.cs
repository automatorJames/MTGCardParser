using Microsoft.Extensions.DependencyInjection;
using MTGDuel.Server.Hubs;
using MTGDuel.Server.Views;
using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

[Collection(WithCards.Name)]
public sealed class BookTests(Cards cards) : IDisposable
{
    readonly List<int> _begun = [];
    readonly Calendar _calendar = cards.Services.GetRequiredService<Calendar>();
    readonly BooksModule _books = cards.Services.GetRequiredService<BooksModule>();

    MTGWorld.Server.PlayerView Begin(int color = 4)
    {
        var x = cards.Begin(color, 7);
        _begun.Add(x.Id);
        return x;
    }

    public void Dispose()
    {
        foreach (var id in _begun)
            Assert.True(cards.Store.End(id));
    }

    void Give(int player, IEnumerable<string> names, string set = "lea", bool fake = false) => cards.Store.Together(w =>
    {
        foreach (var name in names)
            w.Gain(player, new NewCopy(name, "found", Set: set, Fake: fake));
    });

    int Packs(int player) => cards.Store.Together(w => w.Scalar<int>("select count(*) from WorldPack where PlayerId = @player and Opened is null and SetCode = 'lea'", new { player }));

    [Fact]
    public void Every_set_lies_in_the_collectors_order_with_each_card_once()
    {
        var album = new Album(_calendar, cards.Pool, cards.Market);
        foreach (var set in _calendar.Sets)
        {
            var all = album.Of(set);
            Assert.Equal(set.Cards.SelectMany(x => x).Distinct().Order(), all.Select(x => x.Name).Order());
            var rewards = album.Rewards(set);
            Assert.Equal(all.Select(x => x.Name), rewards.Where(x => x.Key.StartsWith("page/")).SelectMany(x => x.Needs));
            Assert.All(rewards, x => Assert.True(x.Needs.Count > 0 && x.Coins + x.Packs > 0 && x.Gives is not { Count: 0 }, x.Key));
            Assert.All(rewards, x => Assert.True(x.Key.Length <= 48));
        }
        var alpha = album.Of(_calendar.Sets[0]).Select(x => x.Name).ToList();
        Assert.Equal("Animate Wall", alpha[0]);
        Assert.True(alpha.IndexOf("Wrath of God") < alpha.IndexOf("Air Elemental") && alpha.IndexOf("Wild Growth") < alpha.IndexOf("Ankh of Mishra") && alpha.IndexOf("Ankh of Mishra") < alpha.IndexOf("Badlands"));
        Assert.Equal("Black Lotus", Assert.Single(album.Rewards(_calendar.Sets[0])[^1].Gives));
    }

    [Fact]
    public void Only_the_sets_that_are_out_are_in_the_album()
    {
        var x = Begin();
        var album = _books.Album(x.Id);
        Assert.Equal((1, _calendar.Sets.Count - 1), (album.Sets.Count, album.More));
        Assert.Throws<RefusedException>(() => _books.Fetch(x.Id, "page/arabian/1"));
        cards.Game.Release(x.Id);
        Assert.Equal(["alpha", "arabian"], _books.Album(x.Id).Sets.Select(s => s.Key));
    }

    [Fact]
    public void A_full_page_is_paid_once_and_only_when_it_is_full()
    {
        var x = Begin();
        var page = _books.Album(x.Id).Sets[0].Cards.Take(9).Select(c => c.Name).ToList();
        Assert.Throws<RefusedException>(() => _books.Fetch(x.Id, "page/alpha/1"));
        Give(x.Id, page.Skip(1));
        if (x.Cards.All(c => c.Name != page[0]))
            Assert.Contains("One card", Assert.Throws<RefusedException>(() => _books.Fetch(x.Id, "page/alpha/1")).Message);
        // A fake lies in its pocket as if nothing were the matter, but it doesn't count.
        Give(x.Id, page.Take(1), fake: true);
        if (x.Cards.All(c => c.Name != page[0]))
            Assert.Contains("is a fake", Assert.Throws<RefusedException>(() => _books.Fetch(x.Id, "page/alpha/1")).Message);
        Give(x.Id, page.Take(1), "leb");
        var got = _books.Fetch(x.Id, "page/alpha/1");
        Assert.True(got.Coins >= 9 * 4);
        Assert.Equal(x.Coins + got.Coins, got.Player.Coins);
        Assert.Equal(["page/alpha/1"], ((BooksPart)got.Player.Parts["books"]).Prizes);
        Assert.Throws<RefusedException>(() => _books.Fetch(x.Id, "page/alpha/1"));
        Assert.Equal(got.Player.Coins, cards.Game.Now(x.Id).Coins);
        foreach (var key in new[] { null, "", "page", "page/alpha/0", "page/alpha/99", "gold/alpha", "set/alpha" })
            Assert.Throws<RefusedException>(() => _books.Fetch(x.Id, key));
        Assert.Equal(got.Coins, _books.Guide(x.Id).Coins.Single(c => c.Kind == "prize").Came);
    }

    [Fact]
    public void A_whole_set_brings_packs_good_cards_and_its_finest_one()
    {
        var x = Begin();
        var all = _books.Album(x.Id).Sets[0].Cards;
        Give(x.Id, all.Where(c => c.Rarity == 0).Select(c => c.Name));
        Assert.Null(_books.Fetch(x.Id, "commons/alpha").Card);
        Assert.Equal(2, Packs(x.Id));
        Assert.Throws<RefusedException>(() => _books.Fetch(x.Id, "uncommons/alpha"));
        Give(x.Id, all.Where(c => c.Rarity > 0).Select(c => c.Name));
        Assert.Equal(1, _calendar.RarityIn(_books.Fetch(x.Id, "uncommons/alpha").Card, "lea"));
        Assert.Equal(2, _calendar.RarityIn(_books.Fetch(x.Id, "rares/alpha").Card, "lea"));
        Assert.Equal(9, Packs(x.Id));
        var grand = _books.Fetch(x.Id, "set/alpha");
        var copy = grand.Player.Cards.Single(c => c.Name == "Black Lotus").Copies.Single(c => c.Id == grand.Copy);
        Assert.Equal((Condition.Foils, 0, "lea", "prize"), (copy.Foil, copy.Wear, copy.Set, copy.How));
    }

    [Fact]
    public void A_page_may_be_filled_again_with_copies_that_were_won()
    {
        var x = Begin();
        var page = _books.Album(x.Id).Sets[0].Cards.Take(9).Select(c => c.Name).ToList();
        void Again(string how, bool foil, int wear) => cards.Store.Together(w => { foreach (var name in page) w.Gain(x.Id, new NewCopy(name, how, Set: "lea", Foil: foil, Wear: wear)); });
        Again("found", false, 40);
        Assert.Throws<RefusedException>(() => _books.Fetch(x.Id, "clean/alpha/1"));
        var first = _books.Fetch(x.Id, "page/alpha/1");
        Assert.Contains("still missing", Assert.Throws<RefusedException>(() => _books.Fetch(x.Id, "clean/alpha/1")).Message);
        Again("won", false, 0);
        Assert.Equal((first.Coins * 25 / 100, 0), (_books.Fetch(x.Id, "clean/alpha/1").Coins, Packs(x.Id)));
        Assert.Equal((first.Coins, 1), (_books.Fetch(x.Id, "won/alpha/1").Coins, Packs(x.Id)));
        Assert.Throws<RefusedException>(() => _books.Fetch(x.Id, "won/alpha/1"));
        Assert.Throws<RefusedException>(() => _books.Fetch(x.Id, "foil/alpha/1"));
        Again("found", true, 60);
        if (Condition.Foils)
            Assert.Equal(2, _books.Fetch(x.Id, "foil/alpha/1").Packs);
        foreach (var key in new[] { "foil/alpha/2", "foil/alpha/99", "foil/alpha", "foil/alpha/all" })
            Assert.Throws<RefusedException>(() => _books.Fetch(x.Id, key));
    }

    [Fact]
    public void Eight_of_a_kind_are_pressed_into_a_foil_if_there_are_any()
    {
        if (!Condition.Foils)
        {
            var one = Begin();
            Give(one.Id, Enumerable.Repeat("Air Elemental", 8));
            Assert.Equal(0, _books.Album(one.Id).Press);
            var had = cards.Store.Copies(one.Id).Count;
            Assert.Throws<RefusedException>(() => _books.Press(one.Id, new("Air Elemental", "lea")));
            Assert.Equal(had, cards.Store.Copies(one.Id).Count);
            return;
        }
        // What one begins with is drawn by chance, and it is not to have one of them already.
        var x = Begin();
        while (x.Cards.Any(c => c.Name == "Air Elemental"))
            x = Begin();
        Give(x.Id, Enumerable.Repeat("Air Elemental", 7));
        Give(x.Id, ["Air Elemental"], "2ed", fake: true);
        Assert.Contains("lie flat", Assert.Throws<RefusedException>(() => _books.Press(x.Id, new("Air Elemental", "lea"))).Message);
        Give(x.Id, ["Air Elemental", "Air Elemental"]);
        var got = _books.Press(x.Id, new("Air Elemental", "lea"));
        var left = got.Player.Cards.Single(c => c.Name == "Air Elemental").Copies;
        Assert.Equal(3, left.Count);
        Assert.Contains(left, c => c is { Foil: true, Wear: 0, How: "pressed", Set: "lea" } && c.Id == got.Copy);
        Assert.Throws<RefusedException>(() => _books.Press(x.Id, new("Air Elemental", "lea")));
        // They are worth more apart, so that nobody does it for a living.
        Assert.True(Condition.Foil * 2 < Album.Press);
        var hoard = _books.Guide(x.Id).Hoard;
        Assert.Equal((10, 1), (hoard.Came.Single(c => c.Kind == "found").Times, hoard.Foils));
    }

    [Fact]
    public void The_same_prize_asked_for_twice_at_once_is_paid_once()
    {
        var x = Begin();
        Give(x.Id, _books.Album(x.Id).Sets[0].Cards.Take(9).Select(c => c.Name));
        var got = 0;
        Parallel.For(0, 6, _ => { try { _books.Fetch(x.Id, "page/alpha/1"); Interlocked.Increment(ref got); } catch (RefusedException) { } });
        Assert.Equal(1, got);
    }

    [Fact]
    public void What_was_seen_of_a_deck_goes_by_the_players_own_screen()
    {
        var rival = Rivals.Of("Craw Wurm");
        var names = rival.Deck.Select(x => x.Name).Take(4).ToList();
        static ObjectView Thing(int id, int owner, string name, bool hidden = false, bool token = false) => new(id, "Battlefield", owner, owner, hidden, name, name, Token: token);
        var view = new SeatView("m", 1, 0, 5, 0, "Main", 0, [], [Thing(1, 1, names[0]), Thing(2, 1, names[0]), Thing(3, 0, names[1]), Thing(4, 1, names[2], hidden: true), Thing(5, 1, "Nonsense")], [], true, 1, false);
        LogLine[] lines = [new(0, 1, "cast", "", Cards: [names[1], names[3]]), new(1, 1, "turn", "")];
        Assert.Equal(new Dictionary<string, int> { [names[0]] = 2, [names[3]] = 1 }, BooksModule.Seen(rival, view, lines, [names[1], "Forest"]));
        Assert.Empty(BooksModule.Seen(rival, null, [], []));
    }

    [Fact]
    public void After_a_duel_the_guide_knows_the_foe_the_ante_and_what_was_seen()
    {
        var x = Begin();
        var duels = cards.Services.GetRequiredService<Duels>();
        var matches = cards.Services.GetRequiredService<MatchRegistry>();
        var duel = duels.Begin(x.Id, new Challenge("Craw Wurm", "Craw Wurm", 3, 30));
        // Until there is something to be seen: they begin with two lands in play.
        for (var i = 0; i < 3000 && matches.Get(duel.Match).Snapshot(0).View is null; i++)
            Thread.Sleep(10);
        Assert.False(duels.Leave(x.Id, duel.Id).Won);
        var guide = _books.Guide(x.Id);
        var row = Assert.Single(guide.Duels);
        Assert.Equal(("Craw Wurm", "the Craw Wurm", 3, (bool?)false), (row.Creature, row.Foe, row.Strength, row.Won));
        var deck = Assert.Single(guide.Decks);
        Assert.Equal(("Craw Wurm", Rivals.Of("Craw Wurm").DeckName, Rivals.Of("Craw Wurm").Deck.Count), (deck.Creature, deck.Name, deck.Of));
        Assert.Contains(deck.Cards, c => c.Name == duel.Theirs);
        Assert.Contains(deck.Cards, c => c.Name == "Forest" && c.Count >= 2);
    }
}
