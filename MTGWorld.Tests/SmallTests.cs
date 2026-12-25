using MTGWorld.Server;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MTGWorld.Tests;

/// <summary>Hats, the paper, fishing, riddles, the well and the sights, as far as they are the server's.</summary>
[Collection(WithCards.Name)]
public sealed class SmallTests(Cards cards) : IDisposable
{
    readonly List<int> _begun = [];
    Hats Hats => cards.Services.GetRequiredService<Hats>();
    Toys Toys => cards.Services.GetRequiredService<Toys>();

    int Begin(int color = 4)
    {
        var x = cards.Game.Begin(color, 7);
        _begun.Add(x.Id);
        return x.Id;
    }

    public void Dispose()
    {
        foreach (var id in _begun)
            Assert.True(cards.Store.End(id));
    }

    int Coins(int player) => cards.Store.Player(player).Coins;
    void Duel(int player, string foe, bool won) => cards.Store.Together(w => w.Deed(player, "duel", foe, 1, new { won, foe, card = "Lightning Bolt", turns = 7 }));
    string[] Owned(int player) => [.. Hats.Owned(player).Select(x => x.Key)];

    [Fact]
    public void A_hat_is_bought_once_for_its_price_and_only_from_what_is_out()
    {
        var x = Begin();
        cards.Store.Together(w => w.Coins(x, 500));
        var (before, straw) = (Coins(x), Hats.All.First(h => h.Key == "straw"));
        Hats.Buy(x, new("straw", 3));
        Assert.Equal(before - straw.Price, Coins(x));
        Assert.Equal(["straw"], Owned(x));
        Assert.Throws<RefusedException>(() => Hats.Buy(x, new("straw", 3)));
        Assert.Throws<RefusedException>(() => Hats.Buy(x, new("crown", 3)));
        Assert.Equal(before - straw.Price, Coins(x));
    }

    [Fact]
    public void A_hat_that_costs_too_much_stays_with_the_hatter()
    {
        var x = Begin();
        cards.Store.Together(w => w.Coins(x, 10 - Coins(x)));
        Assert.Throws<RefusedException>(() => Hats.Buy(x, new("propeller", 3)));
        Assert.Empty(Owned(x));
    }

    [Fact]
    public void Guardians_hats_are_never_for_sale_and_the_stock_changes()
    {
        var stocks = Enumerable.Range(0, 40).Select(i => Hats.Stock(5, 3, DateTime.UnixEpoch.AddHours(i))).ToList();
        Assert.All(stocks, s => { Assert.Equal(6, s.Hats.Count); Assert.DoesNotContain(s.Hats, Hats.Trophy); });
        Assert.True(stocks.SelectMany(s => s.Hats).Select(h => h.Key).Distinct().Count() == Hats.All.Count(h => !Hats.Trophy(h)));
    }

    [Fact]
    public void A_creature_beaten_three_times_has_lost_its_hat_and_a_lost_duel_wins_none()
    {
        var x = Begin();
        for (var i = 0; i < 4; i++)
            Duel(x, "Serra Angel", false);
        Assert.Empty(Owned(x));
        for (var i = 0; i < 3; i++)
            Duel(x, "Serra Angel", true);
        Assert.Equal(["halo"], Owned(x));
        Duel(x, "ossric", true);
        Assert.Contains("crown", Owned(x));
    }

    [Fact]
    public void The_paper_hears_of_what_was_done_with_the_card_and_its_price()
    {
        var x = Begin();
        Duel(x, "Serra Angel", true);
        var news = cards.Services.GetRequiredService<Mulligan>().Latest(x);
        var one = Assert.Single(news, n => n.Kind == "duel");
        Assert.Equal("Lightning Bolt", one.Card);
        Assert.True(one.Price > 0);
    }

    [Fact]
    public void Fishing_pays_little_and_a_card_from_it_is_one_that_is_out()
    {
        var x = Begin();
        var (chance, at, kinds) = (new Random(4), DateTime.UtcNow, new Dictionary<string, int>());
        var before = Coins(x);
        for (var i = 0; i < 80; i++)
        {
            var c = Toys.Fish(x, chance, at.AddSeconds(i));
            kinds[c.Kind] = kinds.GetValueOrDefault(c.Kind) + 1;
            if (c.Kind == "card")
                Assert.Contains(c.Player.Cards, p => p.Name == c.Card);
        }
        Assert.True(kinds["fish"] > 20);
        Assert.True(kinds["junk"] > 8);
        Assert.InRange(kinds.GetValueOrDefault("card"), 0, 2);
        Assert.InRange(Coins(x) - before, 0, 12 * 7);
    }

    [Fact]
    public void A_line_in_the_water_twice_at_once_is_in_a_knot()
    {
        var x = Begin();
        Toys.Fish(x, new Random(1));
        Assert.Throws<RefusedException>(() => Toys.Fish(x, new Random(2)));
    }

    [Fact]
    public void A_riddle_pays_once_and_a_wrong_answer_gives_nothing_away()
    {
        var x = Begin();
        var (asked, before) = (Toys.Riddle(x), Coins(x));
        Assert.True(asked.Pays);
        var answer = Riddles.All[asked.Riddle].Answer;
        var wrong = Toys.Answer(x, new(asked.Riddle, (answer + 1) % 4));
        Assert.False(wrong.Right);
        Assert.Equal(-1, wrong.Answer);
        Assert.Equal(before, Coins(x));
        Assert.Equal(Toys.RiddleCoins, Toys.Answer(x, new(asked.Riddle, answer)).Coins);
        Assert.Equal(0, Toys.Answer(x, new(asked.Riddle, answer)).Coins);
        Assert.Equal(before + Toys.RiddleCoins, Coins(x));
        Assert.NotEqual(asked.Riddle, Toys.Riddle(x).Riddle);
    }

    [Fact]
    public void Every_question_the_well_is_always_asked_has_an_answer_that_is_out_with_Alpha()
    {
        var x = Begin();
        var (market, calendar) = (cards.Services.GetRequiredService<Market>(), cards.Services.GetRequiredService<ICalendar>());
        cards.Store.Together(w => w.Coins(x, 100));
        Assert.All(Well.Answers, a => Assert.True(a.Count(n => market.Of(n) is { } c && calendar.IsOut(c.Name, 0)) >= 4, string.Join(", ", a)));
        Assert.All(Well.Answers.SelectMany(a => a), n => Assert.NotNull(market.Of(n)));
        var released = cards.Store.Released(x);
        for (var i = 0; i < 20; i++)
            Assert.True(calendar.IsOut(Toys.Ask(x, new(i % 10 == 9 ? null : i % 8, "Who are you?"), new Random(i)).Card, released));
    }

    [Fact]
    public void Each_sight_pays_once_and_the_last_of_them_with_a_rare()
    {
        var x = Begin();
        var before = Coins(x);
        for (var i = 0; i < Toys.Sights; i++)
        {
            var s = Toys.See(x, i, new Random(i));
            Assert.True(s.First);
            Assert.Equal(i == Toys.Sights - 1, s.Card is not null);
        }
        Assert.False(Toys.See(x, 3, new Random(1)).First);
        Assert.Equal(before + Toys.Sights * Toys.SightCoins + Toys.AllSights, Coins(x));
    }
}
