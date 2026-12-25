using MTGWorld.Server;
using Xunit;
using Xunit.Abstractions;

namespace MTGWorld.Tests;

/// <summary>The rules of the lands' stores that need no database: what they ask and give, and how the auction, the dice and the slips go.</summary>
public sealed class StoreRuleTests
{
    [Fact]
    public void No_card_can_be_carried_from_town_to_town_for_a_living()
    {
        for (var worth = 1; worth <= 3000; worth++)
        {
            var least = new Terms(Terms.White, Terms.Least, Terms.Tastes[0]);
            var best = Terms.Gives(worth, true);
            Assert.True(least.Asks(worth) >= best, $"{worth}");
            Assert.True(least.Four(worth) >= best * 4, $"four of {worth}");
            // One may lose by swapping, but never gain on it.
            Assert.True(Terms.Counts(worth, true) <= least.Asks(worth));
        }
    }

    [Fact]
    public void Each_town_has_its_own_terms_and_keeps_them()
    {
        var towns = Enumerable.Range(0, 60).Select(shop => Terms.Of(7, shop, shop % 5)).ToList();
        Assert.All(towns, x => Assert.InRange(x.Percent, Terms.Least, Terms.Most));
        Assert.True(towns.Select(x => x.Percent).Distinct().Count() > 15);
        Assert.True(towns.Select(x => x.Taste.Words).Distinct().Count() > 10);
        Assert.Equal(towns, Enumerable.Range(0, 60).Select(shop => Terms.Of(7, shop, shop % 5)));
        Assert.NotEqual(towns.Select(x => x.Percent), Enumerable.Range(0, 60).Select(shop => Terms.Of(8, shop, shop % 5).Percent));
    }

    [Fact]
    public void The_auction_goes_up_until_nobody_goes_higher_and_never_ends_cheap()
    {
        var chance = new Random(5);
        var won = 0;
        for (var n = 0; n < 2000; n++)
        {
            var worth = chance.Next(8, 700);
            var lot = Stalls.PutUp("Fog", "lea", false, worth, chance);
            var most = worth * 11 / 10;
            while (lot.Won is null)
            {
                var before = lot.Bid;
                (lot, var said) = lot.Next <= most ? Stalls.Bid(lot, lot.Next, chance) : Stalls.Leave(lot, chance);
                Assert.True(lot.Bid >= before);
                Assert.Equal(said.Select(x => x.Bid).Order(), said.Select(x => x.Bid));
                if (said.Count > 0)
                    Assert.Equal((said[^1].Who, said[^1].Bid), (lot.Leader, lot.Bid));
                Assert.All(said, x => Assert.True(x.Bid <= lot.Limits[x.Who]));
            }
            if (lot.Won == true)
            {
                won++;
                Assert.True(lot.Bid >= Terms.Gives(worth, true), $"{lot}");
            }
            Assert.Throws<RefusedException>(() => Stalls.Bid(lot, 9999, chance));
        }
        // Whoever will pay a tenth too much gets nearly everything, and most of it for less.
        Assert.True(won > 1900, $"{won}");
    }

    [Fact]
    public void Nobody_bids_against_themselves_or_too_little()
    {
        var lot = new Lot("Fog", "lea", false, 100, 40, Lot.You, [50, 50, 50, 50]);
        Assert.Throws<RefusedException>(() => Stalls.Bid(lot, 60, new Random(1)));
        Assert.Throws<RefusedException>(() => Stalls.Bid(lot with { Leader = 2 }, 44, new Random(1)));
        Assert.Equal(45, (lot with { Leader = 2 }).Next);
        Assert.Equal(40, (lot with { Leader = null }).Next);
    }

    [Fact]
    public void The_dice_are_a_little_kinder_than_a_coin_and_still_no_living()
    {
        // The best one can do: throw the lower die again when that is likelier to win than what lies there.
        double Beats(int sum) => Enumerable.Range(0, 36).Count(x => sum > x / 6 + x % 6 + 2) / 36.0;
        var wins = Enumerable.Range(0, 36).Average(x =>
        {
            var (a, b) = (x / 6 + 1, x % 6 + 1);
            return Math.Max(Beats(a + b), Enumerable.Range(1, 6).Average(c => Beats(Math.Max(a, b) + c)));
        });
        Assert.InRange(wins, 0.5, 0.62);
        // What is won is sold for at most 65 in a hundred of what it is worth, and a pack costs 112.
        Assert.True(wins * 65 < Stalls.Stake(112), $"{wins}");
        Assert.False(Stalls.Wins([3, 4], [5, 2]));
        Assert.True(Stalls.Wins([4, 4], [5, 2]));
    }

    [Fact]
    public void A_slip_goes_by_the_wear()
    {
        var chance = new Random(3);
        for (var n = 0; n < 200; n++)
        {
            Assert.InRange(Stalls.Score(0, chance), 9.5m, 10);
            Assert.InRange(Stalls.Score(30, chance), 6, 7.5m);
            Assert.InRange(Stalls.Score(100, chance), 1, 1);
            Assert.Equal(0, Stalls.Score(chance.Next(100), chance) * 2 % 1);
        }
    }
}

/// <summary>The stores with real cards, for players in the real database who are deleted again.</summary>
[Collection(WithCards.Name)]
public sealed class StoreTests(Cards cards, ITestOutputHelper output) : IDisposable
{
    readonly List<int> _begun = [];
    readonly StoresModule _module = (StoresModule)cards.Services.GetService(typeof(StoresModule));
    Stores Stores => _module.Stores;

    int Begin(int coins = 20000)
    {
        var x = cards.Game.Begin(4, 7).Id;
        _begun.Add(x);
        cards.Store.Grant(x, coins);
        return x;
    }

    public void Dispose()
    {
        foreach (var id in _begun)
            Assert.True(cards.Store.End(id));
    }

    int Give(int id, string name, int wear = 0, bool fake = false) => cards.Store.Together(w => w.Gain(id, new NewCopy(name, "found", "a test", Wear: wear, Fake: fake)));
    static StoreDeal Deal(int price, int? ware = null, bool four = false, params int[] copies) => new(ware, price, copies, four, "Here");

    [Fact]
    public void Every_taste_is_for_cards_there_are_from_the_start()
    {
        foreach (var taste in Terms.Tastes)
        {
            var n = cards.Market.Values.Count(x => x.Price > 0 && !Starters.IsFree(x.Name) && cards.Calendar.IsOut(x.Name, 0) && cards.Pool.Card(x.Name) is { } card && taste.Likes(card));
            output.WriteLine($"{n,4} {taste.Words}");
            Assert.True(n >= 3, taste.Words);
        }
    }

    [Fact]
    public void A_store_stays_as_it_is_for_a_day_and_deals_at_its_own_prices()
    {
        var id = Begin();
        var x = Stores.View(id, 4, 1, Terms.Red);
        Assert.InRange(x.Cards.Count, 10, 20);
        Assert.Equal(x.Cards, Stores.View(id, 4).Cards);
        var terms = Terms.Of(7, 4, Terms.Red);
        Assert.Equal((terms.Percent, terms.Taste.Words), (x.Percent, x.Taste));
        Assert.All(x.Cards, c => Assert.Equal(terms.Asks(cards.Market.Worth(c.Name, c.Wear, c.Foil)), c.Price));
        var one = x.Cards[0];
        Assert.Throws<RefusedException>(() => Stores.Buy(id, 4, Deal(one.Price + 1, one.Id)));
        var coins = cards.Game.Now(id).Coins;
        var after = Stores.Buy(id, 4, Deal(one.Price, one.Id));
        Assert.Equal(coins - one.Price, after.Player.Coins);
        Assert.DoesNotContain(after.Store.Cards, c => c.Id == one.Id);
        // And back over the counter, for what it says it gives, which is less.
        var copy = after.Player.Cards.First(c => c.Name == one.Name).Copies.First(c => c.How == "bought");
        var gives = after.Store.Gives[copy.Id];
        Assert.True(gives < one.Price);
        Assert.Throws<RefusedException>(() => Stores.Sell(id, 4, Deal(gives + 1, copies: copy.Id)));
        Assert.Equal(coins - one.Price + gives, Stores.Sell(id, 4, Deal(gives, copies: copy.Id)).Player.Coins);
        Assert.Throws<RefusedException>(() => Stores.View(id, 5));
        Assert.Throws<RefusedException>(() => Stores.Bid(id, 4, new LotBid(0, 5, null)));
    }

    [Fact]
    public void The_guild_hall_sells_four_for_three_and_pays_well_for_four()
    {
        var id = Begin();
        var x = Stores.View(id, 1, 0, Terms.White);
        var four = x.Cards.First(c => c.Count == 4);
        var after = Stores.Buy(id, 1, Deal(four.Price * 3, four.Id, true));
        var own = after.Player.Cards.First(c => c.Name == four.Name).Copies;
        Assert.True(own.Count >= 4);
        Assert.DoesNotContain(after.Store.Cards, c => c.Name == four.Name);
        var sold = own.Where(c => c.How == "bought").Select(c => c.Id).ToArray();
        var price = sold.Sum(c => after.Store.Fours[c]);
        Assert.True(price > sold.Sum(c => after.Store.Gives[c]) || four.Price < 4 || after.Store.Gives[sold[0]] == after.Store.Fours[sold[0]]);
        Assert.True(price <= four.Price * 3);
        Assert.Equal(after.Player.Coins + price, Stores.Sell(id, 1, Deal(price, copies: sold)).Player.Coins);
    }

    [Fact]
    public void A_lot_is_bid_on_until_it_is_sold_and_paid_for_once()
    {
        var id = Begin();
        var x = Stores.View(id, 2, 1, Terms.Blue);
        Assert.Equal(3, x.Lots.Count);
        var coins = cards.Game.Now(id).Coins;
        for (var n = 0; n < 80 && Stores.View(id, 2).Lots[1].Won is null; n++)
        {
            var bid = Stores.Bid(id, 2, new LotBid(1, Stores.View(id, 2).Lots[1].Next, "Here"));
            Assert.True(bid.Store.Lots[1].Won is true || bid.Said.Count > 0);
        }
        var lot = Stores.View(id, 2).Lots[1];
        Assert.True(lot.Won);
        var now = cards.Game.Now(id);
        Assert.Equal(coins - lot.Bid, now.Coins);
        Assert.Contains(now.Cards, c => c.Name == lot.Name);
        Assert.False(Stores.Bid(id, 2, new LotBid(0, null, "Here")).Store.Lots[0].Won);
        cards.Store.Together(w => w.Coins(id, -now.Coins));
        Assert.Throws<RefusedException>(() => Stores.Bid(id, 2, new LotBid(2, Stores.View(id, 2).Lots[2].Next, "Here")));
    }

    [Fact]
    public void The_doubtful_tray_tells_once_it_is_paid_for()
    {
        var id = Begin(200000);
        var (real, fake) = (0, 0);
        for (var shop = 0; shop < 6; shop++)
        {
            var tray = Stores.View(id, 100 + shop, 0, Terms.Black).Tray;
            Assert.InRange(tray.Count, 4, 6);
            foreach (var x in tray)
            {
                var after = Stores.Risk(id, 100 + shop, new StallDeal(x.Id, "Here"));
                var copy = after.Player.Cards.First(c => c.Name == x.Name).Copies.First(c => c.Id == after.Cards[0].Copy);
                Assert.Equal(after.Fake, copy.Flaw is not null);
                if (copy.Flaw is not null) fake++; else real++;
                // Even a real one brings less than two of them cost.
                Assert.True(Terms.Gives(copy.Worth, true) <= x.Price * 2);
            }
            Assert.Throws<RefusedException>(() => Stores.Risk(id, 100 + shop, new StallDeal(0, "Here")));
        }
        Assert.True(real > 3 && fake > 3, $"{real} real, {fake} fake");
        Assert.All(Stores.View(id, 100).Cards, c => Assert.True(c.Wear >= 30));
    }

    [Fact]
    public void Dice_are_thrown_for_cards_and_paid_for_beforehand()
    {
        var id = Begin(200000);
        var won = 0;
        var x = Stores.View(id, 3, 0, Terms.Red);
        output.WriteLine(string.Join(", ", x.Dice.Prizes.Select(p => $"{p.Name}: {p.Stake}")));
        for (var n = 0; n < 24; n++)
        {
            var prize = x.Dice.Prizes[n % 8 == 0 ? 1 : 0];
            var before = cards.Game.Now(id).Coins;
            var thrown = Stores.Dice(id, 3, new DiceThrow(prize.Key, null, "Here"));
            Assert.Equal(before - prize.Stake, thrown.Player.Coins);
            Assert.Equal(thrown.Yours, thrown.Store.Dice.Now.Yours);
            Assert.Null(thrown.Theirs);
            var done = Stores.Dice(id, 3, new DiceThrow(null, n % 2 == 0 ? 0 : null, "Here"));
            Assert.Equal(thrown.Yours[1], done.Yours[1]);
            Assert.Equal(Stalls.Wins(done.Yours, done.Theirs), done.Won);
            Assert.Equal(done.Won == true ? prize.Key == "pack" ? 15 : 3 : 0, done.Cards.Count);
            Assert.Null(done.Store.Dice.Now);
            won += done.Won == true ? 1 : 0;
        }
        Assert.InRange(won, 3, 21);
    }

    [Fact]
    public void In_the_treehouse_a_card_is_swapped_for_cards()
    {
        var id = Begin();
        var x = Stores.View(id, 6, 0, Terms.Green);
        var ware = x.Cards.MinBy(c => c.Price);
        Assert.Throws<RefusedException>(() => Stores.Buy(id, 6, Deal(ware.Price, ware.Id)));
        var dear = Give(id, "Shivan Dragon");
        var coins = cards.Game.Now(id).Coins;
        var counts = Stores.View(id, 6).Gives[dear];
        Assert.True(counts >= ware.Price, $"{counts} {ware}");
        var fake = Give(id, "Shivan Dragon", fake: true);
        Assert.Throws<RefusedException>(() => Stores.Swap(id, 6, Deal(0, ware.Id, copies: fake)));
        var after = Stores.Swap(id, 6, Deal(0, ware.Id, copies: dear));
        Assert.Equal(coins, after.Player.Coins);
        Assert.Contains(after.Store.Cards, c => c.Name == "Shivan Dragon");
        Assert.Contains(after.Player.Cards.First(c => c.Name == ware.Name).Copies, c => c.How == "swapped");
        Assert.DoesNotContain(after.Player.Cards.SelectMany(c => c.Copies), c => c.Id == dear);
        // One card of little worth doesn't move the twig.
        var least = Give(id, "Fog", 90);
        var best = after.Store.Cards.MaxBy(c => c.Price);
        Assert.Throws<RefusedException>(() => Stores.Swap(id, 6, Deal(0, best.Id, copies: least)));
    }

    [Fact]
    public void The_machine_grades_a_card_once_and_pays_better_for_it()
    {
        var id = Begin();
        Stores.View(id, 8, 0, Terms.Middle);
        // Something the keeper isn't after anyhow.
        var taste = Terms.Of(7, 8, Terms.Middle).Taste;
        var name = new[] { "Shivan Dragon", "Air Elemental", "Hypnotic Specter" }.First(x => !taste.Likes(cards.Pool.Card(x)));
        var copy = Give(id, name);
        var before = Stores.View(id, 8).Gives[copy];
        var graded = Stores.Grade(id, 8, new StallDeal(copy, null));
        Assert.InRange(graded.Score.Value, 9.5m, 10);
        Assert.True(graded.Store.Gives[copy] > before);
        Assert.NotNull(_module.View(id));
        Assert.Throws<RefusedException>(() => Stores.Grade(id, 8, new StallDeal(copy, null)));
        var fake = Give(id, name, fake: true);
        var told = Stores.Grade(id, 8, new StallDeal(fake, null));
        Assert.True(told.Fake);
        Assert.Null(told.Score);
        Assert.All(graded.Store.Cards, c => Assert.Equal(0, c.Wear));
    }

    [Fact]
    public void The_mystery_slot_gives_something_most_times()
    {
        var id = Begin(100000);
        var price = Stores.View(id, 9, 0, Terms.Middle).Mystery;
        output.WriteLine($"{price} coins a try");
        var (some, back, odd) = (0, 0, 0);
        for (var n = 0; n < 60; n++)
        {
            var coins = cards.Game.Now(id).Coins;
            var x = Stores.Try(id, 9, new StallDeal(null, "Here"));
            Assert.Equal(coins - price + (x.Coins ?? 0), x.Player.Coins);
            if (x.Cards.Count > 0) some++; else if (x.Coins is not null) back++; else odd++;
            Assert.Equal(1, (x.Cards.Count > 0 ? 1 : 0) + (x.Coins is null ? 0 : 1) + (x.Odd is null ? 0 : 1));
        }
        Assert.True(some > 25 && back + odd > 3, $"{some} {back} {odd}");
    }

    [Fact]
    public void A_room_costs_five_coins_and_the_hay_nothing()
    {
        var id = Begin();
        var inn = (InnModule)cards.Services.GetService(typeof(InnModule));
        var coins = cards.Game.Now(id).Coins;
        var night = inn.Sleep(id, "The Inn");
        Assert.False(night.Hay);
        Assert.Equal(coins - InnModule.Room, night.Player.Coins);
        cards.Store.Together(w => w.Coins(id, 3 - night.Player.Coins));
        night = inn.Sleep(id, "The Inn");
        Assert.True(night.Hay);
        Assert.Equal(3, night.Player.Coins);
        Assert.Equal(2, cards.Ledger.Count(id, "slept"));
    }
}
