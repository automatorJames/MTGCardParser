using Dapper;
using Microsoft.Extensions.DependencyInjection;
using MTGDuel.Server.Decks;
using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

/// <summary>Each card a thing of its own: its set, its wear, its sleeves and its story.</summary>
[Collection(WithCards.Name)]
public sealed class CopyTests(Cards cards) : IDisposable
{
    readonly List<int> _begun = [];
    WorldGame Game => cards.Game;
    WorldStore Store => cards.Store;

    PlayerView Begin(int color = 4)
    {
        var x = cards.Begin(color, 7);
        _begun.Add(x.Id);
        return x;
    }

    public void Dispose()
    {
        foreach (var id in _begun)
            Assert.True(Store.End(id));
    }

    int Give(int player, string name, int wear = 0, bool foil = false, bool fake = false) => Store.Together(w => w.Gain(player, new NewCopy(name, "found", Wear: wear, Foil: foil, Fake: fake)));
    void Set(int copy, string to) { using var db = Store.Open(); db.Execute($"update WorldCopy set {to} where CopyId = {copy}"); }
    static Pile Of(PlayerView x, string name) => x.Cards.Single(c => c.Name == name);

    [Fact]
    public void Grades_go_down_with_wear_and_the_price_fast_at_first_and_then_slowly()
    {
        Assert.Equal(["Mint", "Mint", "Near Mint", "Near Mint", "Lightly Played", "Moderately Played", "Heavily Played", "Heavily Played", "Damaged"], new[] { 0, 4, 5, 14, 15, 30, 50, 74, 100 }.Select(x => Condition.Of(x).Name));
        var price = cards.Market.Of("Serra Angel").Price;
        Assert.Equal((price, Condition.Foils ? price * 2 : price, 0), (cards.Market.Worth("Serra Angel", 0, false), cards.Market.Worth("Serra Angel", 0, true), cards.Market.Worth("Serra Angel", 0, false, true)));
        // The first grades cost it most, and each after them less; and all of them more where the card is dear.
        decimal[] cheap = [.. Condition.Grades.Select(x => Condition.Share(x.From, false, false, 20))], dear = [.. Condition.Grades.Select(x => Condition.Share(x.From, false, false, 5000))];
        Assert.Equal(Condition.Grades.Select(x => x.Share), cheap.Select(x => Math.Round(x, 4)));
        Assert.True(cheap[1] - cheap[2] > cheap[4] - cheap[5]);
        Assert.All(cheap.Zip(dear).Skip(1), x => Assert.True(x.Second < x.First));
        // However ragged, a shop asks more for a card than it gives.
        Assert.All(cards.Market.Values.Where(x => x.Price > 0).Take(3000), x => Assert.True(Market.Gives(cards.Market.Worth(x.Name, 100, false)) < cards.Market.Worth(x.Name, 100, false)));
    }

    [Fact]
    public void A_new_game_is_of_Alpha_and_its_piles_tell_of_every_copy()
    {
        var x = Begin();
        Assert.Equal(0, x.Released);
        Assert.All(x.Extras, name => Assert.True(cards.Calendar.IsOut(name, 0), name));
        var growth = Of(x, "Giant Growth");
        Assert.True(growth.Count >= 3);
        Assert.Equal(growth.Count, growth.Copies.Count);
        Assert.All(x.Cards.SelectMany(c => c.Copies), c => Assert.Equal(("lea", "starter", null, 0, 0), (c.Set, c.How, c.From, c.Played, c.Won)));
        Assert.Equal(growth.Copies.Select(c => c.Wear).Order(), growth.Copies.Select(c => c.Wear));
        Assert.Equal(x.Worth, x.Cards.SelectMany(c => c.Copies).Sum(c => c.Worth));
    }

    [Fact]
    public void A_game_from_when_cards_were_counted_has_a_copy_for_each_and_nothing_twice()
    {
        int id;
        using (var db = Store.Open())
        {
            id = db.ExecuteScalar<int>("insert WorldPlayer (Color, Seed, Coins, Created, Played) output inserted.PlayerId values (4, 7, 50, sysutcdatetime(), sysutcdatetime())");
            _begun.Add(id);
            db.Execute("""
                insert WorldCard (PlayerId, Name, Count, Got) values (@id, 'Craw Wurm', 3, '2026-12-24'), (@id, 'Tarmogoyf', 1, '2026-12-24'), (@id, 'Juggernaut', 1, '2026-12-24');
                insert WorldTrade (PlayerId, Kind, Name, Count, Coins, At) values (@id, 'starter', 'Craw Wurm', 2, 0, '2026-12-22'), (@id, 'won', 'Craw Wurm', 1, 0, '2026-12-24'), (@id, 'found', 'Tarmogoyf', 1, 5, '2026-12-24');
                insert WorldAnte (PlayerId, Rival, Yours, Theirs, At, Won) values (@id, 'Craw Wurm', 'Giant Growth', 'Craw Wurm', '2026-12-24', 1), (@id, 'Craw Wurm', 'Giant Growth', 'Craw Wurm', '2026-12-24', 0);
                insert WorldShop (PlayerId, ShopId, Grade, Stocked) values (@id, 3, 0, sysutcdatetime());
                """, new { id });
        }
        // The list of games only looks: a game is moved as it is opened.
        Assert.Equal(5, Game.Players(Visitor.Here).Single(x => x.Id == id).Cards);
        Assert.False(Store.Player(id).Moved);
        var x = Game.Open(id);
        Assert.Equal((6, 5), (x.Released, x.Cards.Sum(c => c.Count)));
        Assert.Equal(["starter", "starter", "won"], Of(x, "Craw Wurm").Copies.Select(c => c.How).Order());
        Assert.Equal("found", Of(x, "Tarmogoyf").Copies[0].How);
        Assert.False(string.IsNullOrEmpty(Of(x, "Tarmogoyf").Copies[0].Set));
        Assert.Equal(("Craw Wurm", 2, 1, 1), cards.Ledger.Duels(id).Select(f => (f.Creature, f.Met, f.Won, f.Lost)).Single());
        Assert.Equal("Giant Growth", cards.Ledger.Latest(id, "duel", 1)[0].Get<string>("card"));
        Assert.Equal(3, cards.Ledger.Count(id, "card", "Craw Wurm"));
        Assert.Equal(15, Game.Shop(id, 3, 0).Cards.Count);
        Assert.Equal(5, Game.Open(id).Cards.Sum(c => c.Count));
        Assert.Equal(5, Store.Counted(id).Sum(c => c.Count));
    }

    [Fact]
    public void Every_duel_wears_an_unsleeved_card_and_one_in_good_sleeves_hardly()
    {
        var x = Begin();
        Store.Together(w => w.Execute("update WorldCopy set Wear = 0 where PlayerId = @Id", new { x.Id }));
        var played = Game.Carried(x.Id).Copies.Select(c => c.Id).ToList();
        var sleeved = played.Take(11).ToList();
        foreach (var id in sleeved)
            Set(id, "Sleeve = 2, SleeveLeft = 31");
        for (var n = 0; n < 32; n++)
            Store.Settle(x.Id, Store.Stake(x.Id, "Juggernaut", "Forest", "Forest", null, new Staked(played, null, null, null, "the Juggernaut", 1, null)), n % 2 == 0);
        var now = Store.Copies(x.Id).ToDictionary(c => c.Id);
        Assert.All(played.Skip(11), id => Assert.Equal(32, now[id].Wear));
        Assert.InRange(sleeved.Average(id => now[id].Wear), 0.3, 3.5);
        Assert.All(played, id => Assert.Equal((32, 16), (now[id].Played, now[id].Won)));
        // The sleeves had thirty-one duels left in them.
        Assert.All(sleeved, id => Assert.Equal((0, 0), (now[id].Sleeve, now[id].SleeveLeft)));
        Assert.All(now.Values.Where(c => !played.Contains(c.Id)), c => Assert.Equal((0, 0), (c.Played, c.Wear)));
    }

    [Fact]
    public void A_ragged_card_stays_out_of_the_deck_until_it_is_sleeved()
    {
        var x = Begin();
        var wurms = Of(x, "Craw Wurm").Copies;
        foreach (var c in wurms)
            Set(c.Id, "Wear = 60");
        var deck = Game.Carried(x.Id);
        Assert.Equal(("Craw Wurm", 2, false), (Assert.Single(deck.Worn), deck.Short, deck.Main.Any(c => c.Name == "Craw Wurm")));
        Assert.Contains("sleeves", Game.Open(x.Id).Decks[0].Problems.Single());
        Assert.Throws<RefusedException>(() => Game.Sleeve(x.Id, 3, new Sleeving(1)));
        Game.Shop(x.Id, 3, 0);
        var sold = Game.Sleeve(x.Id, 3, new Sleeving(1));
        Assert.Equal(Cards.Purse - Condition.Sleeves[1].Price, sold.Player.Coins);
        deck = Game.Carried(x.Id);
        Assert.Equal((0, 0, 23), (deck.Worn.Count, deck.Short, deck.Copies.Count(c => c.Sleeve == 1)));
        Assert.Contains("as good as new", Assert.Throws<RefusedException>(() => Game.Sleeve(x.Id, 3, new Sleeving(1))).Message);
        Assert.Contains("coins", Assert.Throws<RefusedException>(() => Game.Sleeve(x.Id, 3, new Sleeving(3))).Message);
        Assert.Equal(1, Game.Carried(x.Id).Copies[0].Sleeve);
    }

    [Fact]
    public void The_best_copies_are_played_and_one_of_those_is_lost()
    {
        var x = Begin();
        foreach (var c in Of(x, "Craw Wurm").Copies)
            Set(c.Id, "Wear = 20");
        var (mint, worn, stored) = (Give(x.Id, "Craw Wurm"), Give(x.Id, "Craw Wurm", 40), Give(x.Id, "Craw Wurm"));
        Set(stored, "Stored = 1");
        var played = Game.Carried(x.Id).Copies.Where(c => c.Name == "Craw Wurm").ToList();
        Assert.Equal((2, mint), (played.Count, played[0].Id));
        var staked = played[1].Id;
        Store.Settle(x.Id, Store.Stake(x.Id, "Craw Wurm", "Craw Wurm", "Craw Wurm", "none", new Staked([.. played.Select(c => c.Id)], staked, null, null, "the Craw Wurm", 1, null)), false);
        var left = Store.Copies(x.Id).Select(c => c.Id).ToList();
        Assert.DoesNotContain(staked, left);
        Assert.Subset(left.ToHashSet(), new HashSet<int> { mint, worn, stored });
        // What was won says from whom, and is of the creature's own set.
        Store.Settle(x.Id, Store.Stake(x.Id, "Juggernaut", "Craw Wurm", "Juggernaut", "none2", new Staked([], null, null, null, "the Juggernaut", 1, null)), true);
        var won = Store.Copies(x.Id)[0];
        Assert.Equal(("Juggernaut", "won", "the Juggernaut", "lea"), (won.Name, won.How, won.From, won.Set));
    }

    [Fact]
    public void What_was_sold_can_be_had_back_just_as_it_was_for_just_what_was_paid()
    {
        var x = Begin();
        var regret = cards.Services.GetRequiredService<RegretModule>();
        Game.Shop(x.Id, 3, 0);
        var (worn, foil, other) = (Give(x.Id, "Shivan Dragon", 40), Give(x.Id, "Shivan Dragon", 0, true), Give(x.Id, "Fog"));
        Set(worn, "Sleeve = 1, SleeveLeft = 7, Played = 12, Won = 5");
        int Fetches(string name, params int[] ids) => Of(Game.Now(x.Id), name).Copies.Where(c => ids.Contains(c.Id)).Sum(c => Market.Gives(c.Worth));
        Copy[] Had() => [.. Store.Copies(x.Id).OrderBy(c => c.Id)];
        var (coins, had) = (Game.Now(x.Id).Coins, Had());
        Assert.Null(regret.View(x.Id));
        Assert.Throws<RefusedException>(() => regret.Back(x.Id, 3));
        var price = Fetches("Shivan Dragon", worn, foil);
        Game.Sell(x.Id, 3, new Deal("Shivan Dragon", 2, price, Copies: [worn, foil]));
        Assert.Equal(new BackView(3, "sold", "Shivan Dragon", 2, price), regret.View(x.Id));
        Assert.Throws<RefusedException>(() => regret.Back(x.Id, 4));
        // The very same copies, story, sleeves and all, and not a coin more or less.
        Assert.Equal(coins, regret.Back(x.Id, 3).Coins);
        Assert.Equal(had, Had());
        Assert.DoesNotContain(Game.Shop(x.Id, 3, 0).Cards, c => c.Name == "Shivan Dragon" && c.Wear == 40);
        Assert.Null(regret.View(x.Id));
        Assert.Throws<RefusedException>(() => regret.Back(x.Id, 3));
        // One after the other, the latest first, and only while it lies there.
        void SellBoth()
        {
            Game.Sell(x.Id, 3, new Deal("Shivan Dragon", 1, Fetches("Shivan Dragon", worn), Copies: [worn]));
            Game.Sell(x.Id, 3, new Deal("Fog", 1, Fetches("Fog", other), Copies: [other]));
            Assert.Equal("Fog", ((BackView)regret.View(x.Id)).Name);
        }
        SellBoth();
        regret.Back(x.Id, 3);
        Assert.Equal("Shivan Dragon", ((BackView)regret.View(x.Id)).Name);
        Assert.Equal(coins, regret.Back(x.Id, 3).Coins);
        Assert.Equal(had, Had());
        SellBoth();
        Store.Together(w => w.Execute("delete WorldShop where PlayerId = @Id", new { x.Id }));
        Assert.Null(regret.View(x.Id));
        Assert.Throws<RefusedException>(() => regret.Back(x.Id, 3));
        // What was sold isn't for the page to write.
        Assert.Throws<RefusedException>(() => { Store.Keep(x.Id, RegretModule.At, System.Text.Json.JsonDocument.Parse("{}").RootElement); });
    }

    [Fact]
    public void What_was_bought_can_be_taken_back_for_just_what_it_cost_while_nothing_has_come_of_it()
    {
        var x = Begin();
        var regret = cards.Services.GetRequiredService<RegretModule>();
        void Rich() => Store.Together(w => w.Execute("update WorldPlayer set Coins = 5000 where PlayerId = @Id", new { x.Id }));
        Copy[] Had() => [.. Store.Copies(x.Id).OrderBy(c => c.Id)];
        Rich();
        Game.Shop(x.Id, 3, 0);
        var (had, shelf) = (Had(), Game.Shop(x.Id, 3, 0).Cards);
        var (one, two) = (shelf[0], shelf[1]);
        void Buy(ShopCard c) => Game.Buy(x.Id, 3, new Deal(c.Name, 1, c.Price, Ware: c.Id));
        Buy(one);
        Buy(two);
        Assert.Equal(new BackView(3, "bought", two.Name, 1, two.Price), regret.View(x.Id));
        Assert.Equal(5000 - one.Price, regret.Back(x.Id, 3).Coins);
        // Bought and sold again: both are undone, one after the other, though the copy and the ware have been away meanwhile.
        var copy = Had().Except(had).Single();
        Game.Sell(x.Id, 3, new Deal(one.Name, 1, Market.Gives(Of(Game.Now(x.Id), one.Name).Copies.Single(c => c.Id == copy.Id).Worth), Copies: [copy.Id]));
        regret.Back(x.Id, 3);
        Assert.Equal(5000, regret.Back(x.Id, 3).Coins);
        Assert.Equal(had, Had());
        Assert.Equal(shelf.Select(c => (c.Id, c.Name, c.Price, c.Count)).Order(), Game.Shop(x.Id, 3, 0).Cards.Select(c => (c.Id, c.Name, c.Price, c.Count)).Order());
        Assert.Null(regret.View(x.Id));

        // Played with, or an album page paid for: it stays bought.
        Buy(one);
        copy = Had().Except(had).Single();
        Set(copy.Id, "Played = 1");
        Assert.Null(regret.View(x.Id));
        Assert.Throws<RefusedException>(() => regret.Back(x.Id, 3));
        Set(copy.Id, "Played = 0");
        Assert.NotNull(regret.View(x.Id));
        Store.Together(w => w.Deed(x.Id, "prize", "page/lea/1"));
        Assert.Null(regret.View(x.Id));
        Assert.Throws<RefusedException>(() => regret.Back(x.Id, 3));
        // A deal elsewhere, and what was done here is settled.
        Buy(two);
        var there = Game.Shop(x.Id, 4, 0).Cards[0];
        Game.Buy(x.Id, 4, new Deal(there.Name, 1, there.Price, Ware: there.Id));
        Assert.Throws<RefusedException>(() => regret.Back(x.Id, 3));
        regret.Back(x.Id, 4);
        Assert.Null(regret.View(x.Id));
    }

    [Fact]
    public void Nothing_is_a_foil_while_there_are_none()
    {
        if (Condition.Foils)
            return;
        var x = Begin();
        // Not if it is asked for, nor if it was written down as one.
        var id = Give(x.Id, "Shivan Dragon", 0, true);
        Assert.False(Store.Copies(x.Id).Single(c => c.Id == id).Foil);
        Set(id, "Foil = 1");
        Assert.False(Store.Copies(x.Id).Single(c => c.Id == id).Foil);
        Assert.All(Of(Game.Now(x.Id), "Shivan Dragon").Copies, c => Assert.False(c.Foil));
        Assert.Equal(cards.Market.Worth("Shivan Dragon", 0, false), cards.Market.Worth("Shivan Dragon", 0, true));
        Assert.False(new PackCard("Fog", "lea", 0, true).Foil || new Ware("Fog", 1, "lea", true).Foil || new BountyPrize(1, "Fog", "lea", true).Foil);
    }

    [Fact]
    public void A_copy_sells_for_what_it_is_worth_and_lies_in_the_case_as_it_is()
    {
        var x = Begin();
        Game.Shop(x.Id, 3, 0);
        var price = cards.Market.Of("Shivan Dragon").Price;
        var (fresh, rag, foil, fake) = (Give(x.Id, "Shivan Dragon"), Give(x.Id, "Shivan Dragon", 80), Give(x.Id, "Shivan Dragon", 0, true), Give(x.Id, "Shivan Dragon", 0, false, true));
        int Fetches(int copy) => Market.Gives(Of(Game.Now(x.Id), "Shivan Dragon").Copies.Single(c => c.Id == copy).Worth);
        Assert.Equal((price / 2, Condition.Foils ? price : price / 2), (Fetches(fresh), Fetches(foil)));
        Assert.True(Fetches(rag) < price / 7);
        Assert.Contains("a fake", Assert.Throws<RefusedException>(() => Game.Sell(x.Id, 3, new Deal("Shivan Dragon", 1, 1, Copies: [fake]))).Message);
        Assert.Contains("price", Assert.Throws<RefusedException>(() => Game.Sell(x.Id, 3, new Deal("Shivan Dragon", 1, price / 2, Copies: [rag]))).Message);
        var sold = Game.Sell(x.Id, 3, new Deal("Shivan Dragon", 2, Fetches(rag) + Fetches(foil), Copies: [rag, foil]));
        Assert.Equal([fresh, fake], Of(sold.Player, "Shivan Dragon").Copies.Where(c => c.How == "found").Select(c => c.Id).Order());
        var wares = sold.Shop.Cards.Where(c => c.Name == "Shivan Dragon").OrderBy(c => c.Price).ToList();
        Assert.Contains(wares, c => (c.Wear, c.Grade, c.Foil) == (80, "Damaged", false) && c.Price < price / 4);
        Assert.Contains(wares, c => (c.Wear, c.Foil, c.Price) == (0, Condition.Foils, Condition.Foils ? price * 2 : price));
        // Bought back it is the same card, with a new line to its story.
        Store.Grant(x.Id, price);
        var ragged = wares.Single(c => c.Wear == 80);
        var back = Game.Buy(x.Id, 3, new Deal("Shivan Dragon", 1, ragged.Price, ragged.Id, Where: "The Dusty Binder")).Player;
        Assert.Equal((80, "bought", "The Dusty Binder"), Of(back, "Shivan Dragon").Copies.Where(c => c.How == "bought").Select(c => (c.Wear, c.How, c.From)).Single());
    }

    [Fact]
    public void A_shop_has_used_cards_that_are_cheaper()
    {
        var stock = Enumerable.Range(0, 200).SelectMany(seed => cards.Market.Stock(new Random(seed), 1, 6, Store.Printings)).ToList();
        Assert.InRange(stock.Count(x => x.Wear > 0) / (double)stock.Count, 0.2, 0.4);
        Assert.InRange(stock.Count(x => x.Foil), Condition.Foils ? 10 : 0, Condition.Foils ? 120 : 0);
        Assert.All(stock, x => Assert.InRange(x.Wear, 0, 70));
    }
}
