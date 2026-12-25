using Dapper;
using Microsoft.Extensions.DependencyInjection;
using MTGWorld.Server;
using Xunit;
using Xunit.Abstractions;

namespace MTGWorld.Tests;

/// <summary>A shop of one's own: that it pays, but slowly, that looking after it pays better, and that neither lies nor carrying cards about do. And that cards and coins are where they should be.</summary>
[Collection(WithCards.Name)]
public sealed class OwnShopTests(Cards cards, ITestOutputHelper output) : IDisposable
{
    readonly List<int> _begun = [];
    OwnShopModule Mine => cards.Services.GetRequiredService<OwnShopModule>();
    static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public void Dispose()
    {
        foreach (var id in _begun)
            Assert.True(cards.Store.End(id));
    }

    /// <summary>How somebody keeps shop: what they ask of what a card is worth, by how many grades they flatter it, how often they look in, and how many customers a day they wait for at the counter.</summary>
    sealed record Keeper(double Asks = 1, int Flatters = 0, int LooksIn = 2, int Serves = 0, bool Buys = false, bool Forges = false, double Packs = 0, double PerDay = 4, string[] Guards = null);

    /// <summary>
    /// A hundred days of the game's rules, without its database. The player comes by a few cards every day, which would bring half their worth at any store;
    /// one who buys, buys as many as there is room for at the least any store asks. Returns the coins the shop made, all told, and what the same cards would have brought in stores.
    /// </summary>
    (double Made, double Stores, double Stood) Hundred(Keeper k, int seed, int released = 4)
    {
        var chance = new Random(seed);
        var books = new OwnBooks { Cases = 2, Guards = [.. k.Guards ?? []] };
        var (shelf, drawer, copy, coins, stores) = (new List<OwnWare>(), new List<OwnWare>(), 0, 0.0, 0.0);
        string[] creatures = ["Grizzly Bears", "Gray Ogre"];
        OwnWare Make(string name, int wear, bool known, bool fake, DateTime now)
        {
            var (worth, grade) = (cards.Market.Worth(name, wear, false), Array.IndexOf(Condition.Grades, Condition.Of(wear)));
            var label = Math.Max(0, grade - k.Flatters);
            var seems = cards.Market.Worth(name, Math.Min(wear, Condition.Grades[label].From), false);
            // One can't get more for what everybody has seen in a store, so a sensible keeper doesn't ask it.
            var price = known ? Terms.Gives(seems, true) : Math.Max(1, (int)Math.Round(seems * k.Asks));
            return new(++copy, name, cards.Store.Printings.Of(name, released), false, wear, label, price, worth, seems, now, known, fake, 2, cards.Pool.Card(name));
        }
        string Any() => cards.Market.Draw(chance, chance.NextDouble() is var x && x < 0.6 ? 0 : x < 0.88 ? 1 : 2, released).Name;
        void Settle(Minded m) => coins -= m.Owed;
        var seen = Start;
        for (var day = 1; day <= 100; day++)
        {
            var now = Start + day * Custom.Day;
            if (!k.Buys && !k.Forges && k.Packs == 0)
                for (var n = 0; n < k.PerDay; n++)
                {
                    var x = Make(Any(), Condition.Worn(chance, "won"), false, false, now);
                    drawer.Add(x);
                    stores += Market.Gives(x.Worth);
                }
            if (day % k.LooksIn != 0)
                continue;
            Settle(Custom.Mind(books, shelf, seen, now, chance, creatures));
            coins += books.Till;
            books.Till = 0;
            books.News.Clear();
            while (shelf.Count < books.Cases * Custom.Spots)
                if (k.Buys || k.Forges || k.Packs > 0)
                {
                    var name = Any();
                    coins -= k.Forges ? Fakes.Costs(cards.Market.Of(name).Price) : k.Packs > 0 ? cards.Market.Of(name).Price * k.Packs : Math.Max(2, (cards.Market.Of(name).Price * Terms.Least + 99) / 100);
                    shelf.Add(Make(name, 0, k.Buys, k.Forges, now));
                }
                else if (drawer.Count > 0)
                {
                    var best = drawer.MaxBy(x => x.Worth);
                    drawer.Remove(best);
                    shelf.Add(best with { Since = now });
                }
                else
                    break;
            for (var n = 0; n < k.Serves * k.LooksIn; n++)
            {
                now += Custom.Between;
                (string, string, int, int)? Offered() => Any() is var name ? (name, "lea", 0, cards.Market.Worth(name, 0, false)) : null;
                var c = Custom.Call(books, shelf, now, chance, creatures, Offered);
                // Met halfway once or twice, and taken at their word when they are about to go.
                for (var tries = 0; c is not null && c.Wants != "talk"; tries++)
                {
                    var was = c;
                    (c, var price, _) = Custom.Haggle(c, c.Theirs == c.Yours || c.Patience <= 0 ? "take" : tries == 0 ? "firm" : "half", chance);
                    if (price is not { } settled)
                        continue;
                    if (was.Wants == "sell")
                    {
                        coins -= settled;
                        drawer.Add(Make(was.Name, was.Wear, false, false, now));
                    }
                    else if (shelf.Find(x => x.Copy == was.Copy) is { } x && (Custom.Sell(books, was, x, settled, now, chance, false) || x.Fake))
                        shelf.Remove(x);
                    break;
                }
            }
            coins += books.Till;
            books.Till = 0;
            seen = now;
        }
        // What is left over goes to a store, for what a store gives.
        return (coins + shelf.Concat(drawer).Where(x => !x.Fake).Sum(x => (double)(x.Known ? Terms.Gives(x.Worth, true) : Market.Gives(x.Worth))), stores, books.Standing);
    }

    (double Made, double Stores, double Stood) Mean(Keeper k)
    {
        var all = Enumerable.Range(1, 40).Select(seed => Hundred(k, seed)).ToList();
        var x = (Made: all.Average(a => a.Made), Stores: all.Average(a => a.Stores), Stood: all.Average(a => a.Stood));
        output.WriteLine($"{k}: {x.Made:0} coins, the stores would have given {x.Stores:0}; stands at {x.Stood:0}");
        return x;
    }

    [Fact]
    public void A_hundred_days_pay_slowly_and_reward_whoever_looks_after_the_place()
    {
        var (left, minded, served) = (Mean(new(LooksIn: 10)), Mean(new(LooksIn: 2, Guards: ["lock"])), Mean(new(Asks: 1.1, LooksIn: 2, Serves: 8, Guards: ["lock"])));
        var always = Mean(new(Asks: 1.1, LooksIn: 1, Serves: 25, Guards: ["lock"]));
        double Gain((double Made, double Stores, double Stood) x) => x.Made - x.Stores;
        // It earns what it cost in some thirty to forty days if one is about, which is five to seven hours of play.
        Assert.InRange(Gain(served), Custom.Price * 0.8, Custom.Price * 4);
        Assert.True(Gain(minded) > Gain(left) * 1.15, $"{Gain(left)} {Gain(minded)}");
        Assert.True(Gain(served) > Gain(minded) * 1.2, $"{Gain(minded)} {Gain(served)}");
        Assert.True(Gain(left) > 0);
        // One who never leaves it gets no fortune either.
        Assert.True(Gain(always) < Custom.Price * 6);
        // Neither giving things away nor asking the moon does better than asking what is fair.
        Assert.True(minded.Made > Mean(new(Asks: 0.7, Guards: ["lock"])).Made);
        Assert.True(minded.Made > Mean(new(Asks: 1.35, Guards: ["lock"])).Made);
    }

    [Fact]
    public void Nothing_is_to_be_had_by_buying_cards_to_sell_them_again()
    {
        Assert.True(Mean(new(Buys: true)).Made < 0);
        Assert.True(Mean(new(Buys: true, Serves: 20, LooksIn: 1)).Made < 0);
        // Not even one card at a time, whatever it is worth, for anybody, with everything in its favor.
        var books = new OwnBooks { Standing = 100, Rush = new("lea", Start + Custom.Talk), Trophies = ["a", "b", "c", "d"] };
        foreach (var worth in Enumerable.Range(1, 400).Concat([1000, 5000]))
        {
            var x = new OwnWare(1, "Fog", "lea", false, 0, 0, worth, worth, worth, Start, true, false, 0, cards.Pool.Card("Fog"));
            var least = new Terms(Terms.White, Terms.Least, Terms.Tastes[0]);
            foreach (var taste in Terms.Tastes)
                Assert.True(Custom.Limit(new(1, null, int.MaxValue, 1.1, taste), x, books, Start, Custom.InPerson) <= least.Asks(worth));
        }
    }

    [Fact]
    public void Opening_packs_to_fill_the_shelves_is_no_living()
    {
        // A pack costs less than what is in it (Pack.Share), but not even waiting behind the counter for whoever wants a card most gets that back.
        foreach (var asks in new[] { 1, 1.15, 1.3 })
            Assert.True(Mean(new(Asks: asks, Packs: Pack.Share, Serves: 8, LooksIn: 1, Guards: ["lock"])).Made < 0, $"{asks}");
    }

    [Fact]
    public void Drafting_to_fill_the_shelves_is_hardly_one_either()
    {
        // The dearest cards of a draft cost four fifths of their worth (DraftTests). Somebody who stands behind the counter for twenty customers every day makes some coins a day of it.
        foreach (var asks in new[] { 1, 1.1, 1.2 })
            Assert.True(Mean(new(Asks: asks, Packs: 0.8, Serves: 20, LooksIn: 1, Guards: ["lock"])).Made < 100 * 40, $"{asks}");
    }

    [Fact]
    public void Lies_do_not_pay()
    {
        var honest = Mean(new(Guards: ["lock"]));
        var liar = Mean(new(Flatters: 2, Guards: ["lock"]));
        Assert.True(liar.Made < honest.Made * 0.85, $"{liar.Made} {honest.Made}");
        Assert.True(liar.Stood < 30 && honest.Stood > 70, $"{liar.Stood} {honest.Stood}");
        Assert.True(Mean(new(Forges: true)).Made < 0);
        Assert.True(Mean(new(Forges: true, Asks: 0.6)).Made < 0);
    }

    [Fact]
    public void However_long_one_is_away_it_is_no_more_than_three_hours_custom()
    {
        int Sold(TimeSpan away)
        {
            var sold = 0;
            for (var seed = 0; seed < 60; seed++)
            {
                var shelf = Enumerable.Range(1, 400).Select(n => new OwnWare(n, $"{n}", "lea", false, 0, 0, 5, 10, 10, Start, false, false, 0, null)).ToList();
                sold += Custom.Mind(new OwnBooks(), shelf, Start, Start + away, new Random(seed), []).Sold.Count;
            }
            return sold;
        }
        var (hours, week) = (Sold(TimeSpan.FromHours(3)), Sold(TimeSpan.FromDays(7)));
        Assert.InRange(week, hours * 0.8, hours * 1.2);
        Assert.InRange(Sold(TimeSpan.FromMinutes(60)), hours * 0.25, hours * 0.42);
    }

    [Fact]
    public void Haggling_comes_to_an_end_and_nobody_goes_further_than_they_would()
    {
        var chance = new Random(3);
        string[] moves = ["firm", "half", "pack"];
        for (var n = 0; n < 4000; n++)
        {
            var buys = n % 2 == 0;
            var limit = chance.Next(5, 300);
            var c = new Caller(1, null, buys ? "buy" : "sell", Start, Yours: buys ? limit + chance.Next(-3, 90) : Math.Max(1, limit - chance.Next(-3, 90)), Theirs: buys ? limit * 3 / 4 : limit * 5 / 4, Limit: limit, Patience: chance.Next(1, 4));
            for (var rounds = 0; c is not null; rounds++)
            {
                Assert.True(rounds < 6);
                var (was, move) = (c, moves[chance.Next(buys ? 3 : 2)]);
                (c, var price, _) = Custom.Haggle(c, move, chance, 30);
                if (price is { } p)
                    Assert.True(buys ? p <= limit + (move == "pack" ? 18 : 0) && p <= was.Yours : p >= limit && p >= was.Yours, $"{was} {move} {p}");
                else if (c is not null)
                    Assert.True(buys ? c.Theirs >= was.Theirs && c.Theirs <= limit : c.Theirs <= was.Theirs && c.Theirs >= limit);
            }
        }
    }

    PlayerView Begin(int coins = 3000)
    {
        var x = cards.Game.Begin(4, 7);
        _begun.Add(x.Id);
        cards.Store.Grant(x.Id, coins);
        cards.Store.Together(w => Links.Make(w, x.Id, 12, "Mossford", "bounty"));
        return cards.Game.Open(x.Id);
    }
    static OwnShopView Shop(PlayerView x) => ((OwnPart)x.Parts["ownshop"]).Shop;
    /// <summary>Copies the carried deck can do without.</summary>
    List<Copy> Spare(int id)
    {
        var deck = cards.Game.Carried(id).Copies.Select(c => c.Id).ToHashSet();
        return [.. cards.Store.Copies(id).Where(c => !deck.Contains(c.Id) && !Starters.IsFree(c.Name))];
    }

    [Fact]
    public void Only_a_friend_of_the_town_gets_the_shop_and_only_one()
    {
        var x = Begin();
        Assert.Null(Shop(x));
        Assert.Throws<RefusedException>(() => Mine.Open(x.Id, new(13, "Elsewhere", 4, "The Bent Corner")));
        Assert.Throws<RefusedException>(() => Mine.Open(x.Id, new(12, "Mossford", 4, " ")));
        var y = Mine.Open(x.Id, new(12, "Anything", 4, "  The Bent   Corner ")).Player;
        Assert.Equal((x.Coins - Custom.Price, "The Bent Corner", "Mossford", 12), (y.Coins, Shop(y).Name, Shop(y).TownName, Shop(y).Spots));
        Assert.Throws<RefusedException>(() => Mine.Open(x.Id, new(12, "Mossford", 4, "Another")));
        var poor = Begin(10);
        Assert.Throws<RefusedException>(() => Mine.Open(poor.Id, new(12, "Mossford", 4, "The Bent Corner")));
        Assert.Null(Shop(cards.Game.Open(poor.Id)));
    }

    [Fact]
    public void Cards_on_the_shelf_are_still_ones_own_and_what_is_sold_is_in_the_box()
    {
        var x = Begin();
        Mine.Open(x.Id, new(12, "Mossford", 4, "Shop"));
        var needed = cards.Game.Carried(x.Id).Copies[0];
        if (cards.Store.Copies(x.Id).Count(c => c.Name == needed.Name) == cards.Game.Carried(x.Id).Copies.Count(c => c.Name == needed.Name))
            Assert.Throws<RefusedException>(() => Mine.Lay(x.Id, [new(needed.Id, 5)]));
        var spare = Spare(x.Id).Take(6).ToList();
        Assert.Throws<RefusedException>(() => Mine.Lay(x.Id, [new(spare[0].Id, 0)]));
        var y = Mine.Lay(x.Id, [.. spare.Select(c => new LaidOut(c.Id, 1))]);
        Assert.Equal(spare.Select(c => c.Id).Order(), Shop(y).Shelf.Select(c => c.Copy).Order());
        Assert.Equal(x.Cards.Sum(c => c.Count), y.Cards.Sum(c => c.Count));
        Assert.Empty(y.Decks[0].Problems);
        // Taken in again it is as it was.
        y = Mine.Take(x.Id, [spare[0].Id]);
        Assert.False(cards.Store.Copies(x.Id).First(c => c.Id == spare[0].Id).Stored);
        // Three hours later a good deal of it is gone, for a coin each.
        y = Mine.Enter(x.Id, DateTime.UtcNow.AddHours(3));
        var shop = Shop(y);
        Assert.True(shop.Shelf.Count < 5);
        Assert.Equal(cards.Store.Copies(x.Id).Where(c => c.Stored).Select(c => c.Id).Order(), shop.Shelf.Select(c => c.Copy).Order());
        Assert.NotEmpty(shop.News);
        var coins = y.Coins;
        y = Mine.Empty(x.Id);
        Assert.Equal((coins + shop.Till, 0), (y.Coins, Shop(y).Till));
        Assert.Empty(Shop(Mine.Read(x.Id)).News);
    }

    [Fact]
    public void Somebody_comes_to_the_counter_and_what_is_settled_there_changes_hands()
    {
        var x = Begin();
        Mine.Open(x.Id, new(12, "Mossford", 4, "Shop"));
        Mine.Lay(x.Id, [.. Spare(x.Id).Take(12).Select(c => new LaidOut(c.Id, Math.Max(1, cards.Market.Worth(c))))]);
        var (now, sold, bought) = (DateTime.UtcNow, 0, 0);
        for (var n = 0; n < 60 && (sold == 0 || bought == 0); n++)
        {
            now += Custom.Between + TimeSpan.FromSeconds(1);
            var before = Mine.Next(x.Id, now);
            var c = Shop(before).Caller;
            Assert.NotNull(c);
            // Asked again at once, it is still the same one.
            Assert.Equal(c, Shop(Mine.Next(x.Id, now)).Caller);
            var after = Mine.Say(x.Id, "take", now);
            Assert.Null(Shop(after.Player).Caller);
            if (c.Wants == "sell")
            {
                bought++;
                Assert.Equal((before.Coins - c.Theirs, before.Cards.Sum(p => p.Count) + 1), (after.Player.Coins, after.Player.Cards.Sum(p => p.Count)));
                Assert.Contains(cards.Store.Copies(x.Id), o => o.Name == c.Name && o.How == "counter");
            }
            else if (c.Wants == "buy")
            {
                sold++;
                Assert.Equal((Shop(before).Till + c.Theirs, before.Cards.Sum(p => p.Count) - 1), (Shop(after.Player).Till, after.Player.Cards.Sum(p => p.Count)));
                Assert.DoesNotContain(cards.Store.Copies(x.Id), o => o.Id == c.Copy);
            }
        }
        Assert.True(sold > 0 && bought > 0);
        Assert.Throws<RefusedException>(() => Mine.Say(x.Id, "take", now));
    }

    [Fact]
    public void Prices_are_the_towns_and_the_store_there_hears_what_was_paid_at_the_counter()
    {
        var x = Begin();
        Mine.Open(x.Id, new(12, "Mossford", 4, "Shop", 3));
        var at = new Place(7, 12, 4, 3, cards.Store.Released(x.Id));
        var (rates, copies) = (Mine.Rates(x.Id), cards.Store.Copies(x.Id).Where(c => !Starters.IsFree(c.Name)).ToList());
        Assert.All(copies, c => Assert.Equal(cards.Market.Here(at, c), rates[c.Id].Rate));
        Assert.Contains(rates.Values, r => r.Percent != 100);
        // On a later day they are that day's.
        Mine.Enter(x.Id, day: 40);
        Assert.All(copies, c => Assert.Equal(cards.Market.Here(at with { Day = 40 }, c), Mine.Rates(x.Id)[c.Id].Rate));
        var now = DateTime.UtcNow;
        for (var n = 0; n < 80; n++)
        {
            now += Custom.Between + TimeSpan.FromSeconds(1);
            var c = Shop(Mine.Next(x.Id, now)).Caller;
            Mine.Say(x.Id, c.Wants == "sell" ? "take" : "no", now);
            if (c.Wants != "sell")
                continue;
            var copy = cards.Store.Copies(x.Id).First(o => o.How == "counter");
            Assert.Equal(c.Theirs, cards.Store.Together(w => Receipts.Of(w, x.Id, 12))[copy.Id]);
            return;
        }
        Assert.Fail("Nobody had anything to sell.");
    }

    [Fact]
    public void What_a_burglar_takes_is_at_the_pawnshop_and_a_dragon_sees_to_burglars()
    {
        var x = Begin();
        Mine.Open(x.Id, new(12, "Mossford", 4, "Shop"));
        // At such prices nothing is sold.
        var laid = Spare(x.Id).Where(c => cards.Market.Worth(c) is > 0 and <= NightModule.Dearest).Take(12).ToList();
        Mine.Lay(x.Id, [.. laid.Select(c => new LaidOut(c.Id, 90_000))]);
        var (now, night) = (DateTime.UtcNow, cards.Services.GetRequiredService<NightModule>());
        for (var n = 0; n < 30 && night.AllPawned(x.Id).Count == 0; n++)
            Mine.Enter(x.Id, now += TimeSpan.FromHours(3));
        var pawned = Assert.Single(night.AllPawned(x.Id));
        Assert.Contains(laid, c => c.Name == pawned.Name);
        night.Redeem(x.Id, pawned.Id);
        var back = cards.Store.Copies(x.Id).Where(c => !c.Stored).Select(c => c.Id).Intersect(laid.Select(c => c.Id));
        Assert.Single(back);
        Mine.Fit(x.Id, "dragon");
        Assert.Throws<RefusedException>(() => Mine.Fit(x.Id, "dragon"));
        var left = Shop(Mine.Read(x.Id)).Shelf.Count;
        for (var n = 0; n < 10; n++)
            Mine.Enter(x.Id, now += TimeSpan.FromHours(3));
        Assert.Equal(left, Shop(cards.Game.Open(x.Id)).Shelf.Count);
    }

    [Fact]
    public void A_new_set_makes_a_rush_and_only_what_was_won_goes_on_the_wall()
    {
        var x = Begin();
        Mine.Open(x.Id, new(12, "Mossford", 4, "Shop"));
        Assert.Throws<RefusedException>(() => Mine.Furnish(x.Id, new("Shop", 1, 2, 3, null, ["guardian/quibble"])));
        Assert.Throws<RefusedException>(() => Mine.Furnish(x.Id, new("Shop", 1, 2, 3, "matMap", [])));
        cards.Store.Together(w =>
        {
            w.Deed(x.Id, "dungeon", "crypt");
            Things.Give(w, x.Id, "matMap");
        });
        var y = Mine.Furnish(x.Id, new("Moths & Sons", 1, 2, 3, "matMap", ["dungeon/crypt"]));
        Assert.Equal(("Moths & Sons", "matMap", 6), (Shop(y).Name, Shop(y).Mat, Shop(y).Charm));
        Assert.Null(Shop(y).Rush);
        Assert.Equal("arn", Shop(cards.Game.Release(x.Id)).Rush.Set);
    }
}
