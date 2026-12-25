using Microsoft.Extensions.DependencyInjection;
using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

/// <summary>What the night market has, what it asks, and what it gives.</summary>
[Collection(WithCards.Name)]
public sealed class NightMarketTests(Cards cards) : IDisposable
{
    readonly List<int> _begun = [];
    MarketModule Market => cards.Services.GetRequiredService<MarketModule>();
    NightModule Night => cards.Services.GetRequiredService<NightModule>();

    int Begin(int coins = 1000)
    {
        var x = cards.Game.Begin(4, 7);
        _begun.Add(x.Id);
        cards.Store.Together(w => w.Coins(x.Id, coins - x.Coins));
        return x.Id;
    }

    public void Dispose()
    {
        foreach (var id in _begun)
            Assert.True(cards.Store.End(id));
    }

    int Give(int player, string name, int wear = 0, bool fake = false) => cards.Store.Together(w => w.Gain(player, new NewCopy(name, "found", Wear: wear, Fake: fake)));

    [Fact]
    public void A_night_has_its_wares_and_keeps_them_and_all_of_them_are_out()
    {
        var x = Begin();
        var one = Market.Look(x, 3);
        Assert.Equal((MarketModule.Pledges, MarketModule.Doubts, MarketModule.Oddities), (one.Pawned.Count, one.Doubtful.Count, one.Odd.Count));
        Assert.All(one.Pawned.Concat(one.Doubtful), w => Assert.True(cards.Calendar.IsOut(w.Name, 0), w.Name));
        Assert.Contains(one.Odd, o => o.Key == "matMarket");
        Assert.All(one.Odd, o => Assert.Equal(Swag.Night, Swag.Of(o.Key).From));
        Assert.Equal(one.Pawned, Market.Look(x, 3).Pawned);
        // A night that is over doesn't come back, and the next one has others.
        var next = Market.Look(x, 5);
        Assert.NotEqual(one.Pawned, next.Pawned);
        Assert.Equal(5, Market.Look(x, 3).Night);
        Assert.Equal(next.Pawned, Market.Look(x, 3).Pawned);
    }

    [Fact]
    public void Nothing_bought_here_can_be_sold_for_more_anywhere()
    {
        var x = Begin();
        for (var night = 1; night <= 40; night++)
        {
            var it = Market.Look(x, night);
            Assert.All(it.Pawned, w =>
            {
                var worth = cards.Market.Worth(w.Name, w.Wear, w.Foil);
                Assert.True(w.Price > Terms.Gives(worth, true) && w.Price <= Math.Max(2, worth), $"{w.Name}: {w.Price} of {worth}");
            });
            // Whoever knows a fake when they see one makes a little by it, and no more in a whole night than one robber has on them.
            var real = it.Doubtful.Where(w => w.Flaw is null).Sum(w => Terms.Gives(cards.Market.Worth(w.Name, w.Wear, false), true) - w.Price);
            Assert.InRange(real, -1000, 90);
            Assert.All(it.Doubtful, w => Assert.True(w.Flaw is null || Fakes.Craft(w.Flaw) > 0));
        }
    }

    [Fact]
    public void A_fake_fetches_less_than_it_takes_to_come_by_one()
    {
        var x = Begin();
        foreach (var name in new[] { "Black Lotus", "Shivan Dragon", "Air Elemental", "Grizzly Bears", "Healing Salve" })
        {
            var id = Give(x, name, fake: true);
            var copy = cards.Store.Copies(x).First(c => c.Id == id);
            var (price, fetches) = (cards.Market.Of(name).Price, Market.Fetches(copy));
            Assert.InRange(fetches, 1, MarketModule.Paper);
            Assert.True(fetches < Fakes.Costs(price));
            // On the trays about every other card is a fake, so that both together must bring less than two of them cost.
            var worth = cards.Market.Worth(name, 0, false);
            Assert.True(worth < 10 || fetches + Terms.Gives(worth, true) < 2 * ((worth * 36 + 99) / 100), $"{name}: {fetches} and {Terms.Gives(worth, true)} of {worth}");
        }
    }

    [Fact]
    public void What_no_store_wants_is_bought_and_nothing_else()
    {
        var x = Begin(100);
        var (fake, ragged, clean) = (Give(x, "Shivan Dragon", fake: true), Give(x, "Serra Angel", 80), Give(x, "Air Elemental"));
        var wanted = Market.Look(x, 1).Wanted.ToDictionary(w => w.Copy);
        Assert.True(wanted[fake].Fake && !wanted[ragged].Fake && !wanted.ContainsKey(clean));
        // More than the stores usually give for one in such a state.
        Assert.True(wanted[ragged].Coins >= Terms.Gives(cards.Market.Worth("Serra Angel", 80, false), false));
        Assert.Equal(100 + wanted[fake].Coins, Market.Sell(x, 1, fake).Player.Coins);
        var after = Market.Sell(x, 1, ragged);
        Assert.Equal(100 + wanted[fake].Coins + wanted[ragged].Coins, after.Player.Coins);
        Assert.DoesNotContain(after.Market.Wanted, w => w.Copy == ragged || w.Copy == fake);
        Assert.Throws<RefusedException>(() => Market.Sell(x, 1, clean));
        Assert.Throws<RefusedException>(() => Market.Sell(x, 1, ragged));
    }

    [Fact]
    public void What_is_bought_is_the_players_and_gone_from_the_stall()
    {
        var x = Begin();
        var it = Market.Look(x, 2);
        var (pledge, doubt, odd) = (it.Pawned[1], it.Doubtful[2], it.Odd[0]);
        var got = Market.Buy(x, 2, pledge.Id, false);
        Assert.Equal((1000 - pledge.Price, null), (got.Player.Coins, got.Fake));
        Assert.DoesNotContain(got.Market.Pawned, w => w.Id == pledge.Id);
        Assert.Contains(cards.Store.Copies(x), c => c.Name == pledge.Name && c is { How: "bought", From: "the night market" } && c.Wear == pledge.Wear && c.Set == pledge.Set);
        Assert.Throws<RefusedException>(() => Market.Buy(x, 2, pledge.Id, false));
        got = Market.Buy(x, 2, doubt.Id, true);
        Assert.Equal(doubt.Flaw is not null, got.Fake);
        Assert.Contains(cards.Store.Copies(x), c => c.Name == doubt.Name && c.From == "the night market" && c.Flaw == doubt.Flaw && c.Fake == got.Fake);
        var coins = got.Player.Coins;
        got = Market.Odd(x, 2, odd.Key);
        Assert.Equal(coins - odd.Price, got.Player.Coins);
        Assert.Throws<RefusedException>(() => Market.Odd(x, 2, odd.Key));
        Assert.Throws<RefusedException>(() => Market.Odd(x, 2, "matRug"));
        // What one has isn't offered again, but for sleeves, which are used up.
        Assert.DoesNotContain(Market.Look(x, 4).Odd, o => o.Key == odd.Key && o.Kind != "sleeves");
    }

    [Fact]
    public void Ones_own_card_costs_less_by_night_than_off_the_shelf_at_an_inn_and_comes_back_as_it_was()
    {
        var x = Begin();
        var copy = Give(x, "Air Elemental", 7);
        Loot loot;
        do loot = Night.Rob(x, "hush", "card").Loot; while (loot.Card != "Air Elemental");
        Night.Gone(x, loot.Id);
        var here = Assert.Single(Market.Look(x, 1).Own);
        var kept = Assert.Single(Night.AllPawned(x, true));
        Assert.True(here.Price < kept.Price && kept.Price < here.Worth / 2 + 2);
        var got = Market.Redeem(x, 1, loot.Id);
        Assert.Equal(1000 - here.Price, got.Player.Coins);
        Assert.Empty(got.Market.Own);
        Assert.Contains(cards.Store.Copies(x), c => c.Id == copy && c.Wear == 7);
    }

    [Fact]
    public void Soup_is_three_coins_or_what_there_is()
    {
        var x = Begin(4);
        Assert.Equal((3, 1), Market.Eat(x) is var a ? (a.Coins, a.Player.Coins) : default);
        Assert.Equal((1, 0), Market.Eat(x) is var b ? (b.Coins, b.Player.Coins) : default);
        Assert.Equal((0, 0), Market.Eat(x) is var c ? (c.Coins, c.Player.Coins) : default);
    }
}
