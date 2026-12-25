using Microsoft.Extensions.DependencyInjection;
using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

/// <summary>One card is pinned at a time, and the world leans toward it a little.</summary>
[Collection(WithCards.Name)]
public sealed class WishTests(Cards cards) : IDisposable
{
    readonly List<int> _begun = [];
    readonly WishModule _wishes = cards.Services.GetRequiredService<WishModule>();
    readonly StoresModule _stores = cards.Services.GetRequiredService<StoresModule>();
    readonly WildModule _wild = cards.Services.GetRequiredService<WildModule>();
    const string Dragon = "Serra Angel";

    int Begin()
    {
        var x = cards.Game.Begin(4, 7);
        _begun.Add(x.Id);
        cards.Store.Together(w => w.Coins(x.Id, 50000));
        return x.Id;
    }

    public void Dispose()
    {
        foreach (var id in _begun)
            Assert.True(cards.Store.End(id));
    }

    WishView Now(int player) => (WishView)cards.Game.Now(player).Parts.GetValueOrDefault("wish");

    [Fact]
    public void A_missing_card_is_pinned_one_at_a_time_and_the_pin_comes_out_when_it_comes()
    {
        var x = Begin();
        Assert.Null(Now(x));
        Assert.Throws<RefusedException>(() => _wishes.Pin(x, new("Juz\u00e1m Djinn", "arn", 1)));
        Assert.Throws<RefusedException>(() => _wishes.Pin(x, new("Forest", "lea", 1)));
        _wishes.Pin(x, new("Clone", "lea", 1));
        _wishes.Pin(x, new(Dragon, "leb", 1));
        Assert.Equal(new(Dragon, "lea", null), Now(x));
        cards.Store.Together(w => w.Gain(x, new NewCopy("Clone", "found", Set: "lea")));
        Assert.Null(Now(x).Copy);
        var copy = cards.Store.Together(w => w.Gain(x, new NewCopy(Dragon, "found", Set: "lea")));
        Assert.Equal(new(Dragon, "lea", copy), Now(x));
        Assert.Equal(1, cards.Services.GetRequiredService<Ledger>().Count(x, "wished", Dragon));
        _wishes.Pin(x, new(null, null, 2));
        Assert.Equal(copy, Now(x).Copy);
    }

    [Fact]
    public void From_the_next_day_on_some_towns_have_it_for_the_usual_price()
    {
        var x = Begin();
        var wish = new Wish(Dragon, "lea", 1);
        _wishes.Pin(x, new(wish.Name, wish.Set, wish.Day));
        var towns = Enumerable.Range(20, 24).ToArray();
        bool There(int town, int day) => _stores.Stores.View(x, town, 2, Terms.Red, day).Cards.Any(c => c.Name == Dragon);
        Assert.Null(_wishes.Word(x, 1, towns).Town);
        Assert.True(cards.Market.Of(Dragon).Price < Market.Precious);
        var day = Enumerable.Range(2, 30).First(d => _wishes.Word(x, d, towns).Town is not null);
        var word = _wishes.Word(x, day, towns).Town;
        // They show what is in the case only to somebody with cards of their own.
        cards.Store.Together(w => { for (var i = 0; i < 6; i++) w.Gain(x, new NewCopy("Mox Ruby", "found", Set: "lea")); });
        Assert.True(There(word.Value, day));
        Assert.True(There(word.Value, day));
        var at = new Place(7, 0, Terms.Red, 0, 0);
        var share = Enumerable.Range(2, 300).Average(d => towns.Count(t => WishModule.Lies(cards.Market, at with { Town = t, Day = d }, wish)) / 24.0);
        Assert.InRange(share, 0.2, 0.3);
        Assert.All(towns, t => Assert.False(WishModule.Lies(cards.Market, at with { Town = t, Day = 1 }, wish)));
        // The dearest come a sixth as often.
        var lotus = Enumerable.Range(2, 300).Average(d => towns.Count(t => WishModule.Lies(cards.Market, at with { Town = t, Day = d }, wish with { Name = "Black Lotus" })) / 24.0);
        Assert.InRange(lotus, 0.02, 0.07);
        // And a keeper who misses it has none to sell.
        Assert.All(Enumerable.Range(2, 60), d => { var here = at with { Town = 30, Day = d }; if (cards.Market.Missing(here) is { } own) Assert.False(WishModule.Lies(cards.Market, here, new(own, "lea"))); });
    }

    [Fact]
    public void One_shiny_creature_in_three_has_it_to_lose_unless_it_is_too_precious()
    {
        var gone = Enumerable.Range(0, 600).Count(n => WishModule.Leans(cards.Market, new(Dragon, "lea"), n * 31) is not null);
        Assert.InRange(gone, 150, 250);
        Assert.All(Enumerable.Range(0, 60), n => Assert.Null(WishModule.Leans(cards.Market, new("Black Lotus", "lea"), n)));
        Assert.Null(WishModule.Leans(cards.Market, null, 1));
    }
}
