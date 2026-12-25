using Dapper;
using Microsoft.Extensions.DependencyInjection;
using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

/// <summary>What robbers take, and what becomes of it.</summary>
[Collection(WithCards.Name)]
public sealed class NightTests(Cards cards) : IDisposable
{
    readonly List<int> _begun = [];
    NightModule Night => cards.Services.GetRequiredService<NightModule>();

    PlayerView Begin()
    {
        var x = cards.Game.Begin(4, 7);
        _begun.Add(x.Id);
        return x;
    }

    public void Dispose()
    {
        foreach (var id in _begun)
            Assert.True(cards.Store.End(id));
    }

    static IEnumerable<(int, string, int, bool, int, int, string, string)> All(PlayerView x) =>
        x.Cards.SelectMany(c => c.Copies.Select(o => (o.Id, c.Name, o.Wear, o.Foil, o.Sleeve, o.SleeveLeft, o.How, o.From))).Order();

    [Fact]
    public void A_robber_takes_only_what_the_deck_can_do_without_and_when_caught_gives_back_the_very_same_card()
    {
        var x = Begin();
        cards.Store.Together(w => w.Execute("update WorldCopy set Sleeve = 2, SleeveLeft = 31, Wear = 12 where PlayerId = @Id", new { x.Id }));
        var before = cards.Game.Open(x.Id);
        var deck = cards.Game.Carried(x.Id).Copies.Select(c => c.Id).ToHashSet();
        var taken = new List<Loot>();
        while (Night.Rob(x.Id, "hush", "card").Loot is { Card: not null } loot)
            taken.Add(loot);
        var left = cards.Store.Copies(x.Id);
        Assert.InRange(taken.Count, 8, 14);
        Assert.All(deck, id => Assert.Contains(left, c => c.Id == id));
        Assert.Empty(cards.Game.Open(x.Id).Decks[0].Problems);
        // What stayed though it was no part of the deck was too dear for them.
        Assert.All(left.Where(c => !deck.Contains(c.Id)), c => Assert.True(cards.Market.Worth(c) > NightModule.Dearest));
        foreach (var loot in taken)
            Night.Back(x.Id, loot.Id);
        // Asking twice brings nothing more. And coins were taken when there were no more cards.
        Assert.Equal(All(before), All(Night.Back(x.Id, taken[0].Id)));
        Assert.True(Night.Open(x.Id).Player.Coins == before.Coins);
    }

    [Fact]
    public void Coins_come_back_or_are_gone_and_empty_pockets_give_nothing()
    {
        var x = Begin();
        var loot = Night.Rob(x.Id, "crumpet", "coins");
        Assert.InRange(loot.Loot.Coins, 3, 30);
        Assert.Equal(x.Coins - loot.Loot.Coins, loot.Player.Coins);
        Assert.Equal(x.Coins, Night.Back(x.Id, loot.Loot.Id).Coins);
        var gone = Night.Rob(x.Id, "crumpet", "coins").Loot;
        Night.Gone(x.Id, gone.Id);
        Assert.Equal(x.Coins - gone.Coins, Night.Back(x.Id, gone.Id).Coins);
        Assert.Equal(1, cards.Ledger.Count(x.Id, "robbed"));
        cards.Store.Together(w => w.Execute("update WorldPlayer set Coins = 0 where PlayerId = @Id", new { x.Id }));
        Assert.Null(Night.Rob(x.Id, "wick", "coins").Loot);
        Assert.Throws<RefusedException>(() => Night.Rob(x.Id, "nobody", "coins"));
    }

    [Fact]
    public void A_card_that_is_gone_can_be_bought_back_or_turns_up_on_another_robber()
    {
        var x = Begin();
        var (one, two) = (Night.Rob(x.Id, "hush", "card").Loot, Night.Rob(x.Id, "lapel", "card").Loot);
        Night.Gone(x.Id, one.Id);
        Night.Gone(x.Id, two.Id);
        var pawned = Night.AllPawned(x.Id);
        Assert.Equal([two.Id, one.Id], pawned.Select(p => p.Id));
        Assert.All(pawned, p => Assert.True(p.Price <= Math.Max(2, p.Worth / 2)));
        cards.Store.Together(w => w.Execute("update WorldPlayer set Coins = 100 where PlayerId = @Id", new { x.Id }));
        var now = Night.Redeem(x.Id, one.Id);
        Assert.Equal(100 - pawned[1].Price, now.Coins);
        Assert.Contains(now.Cards, c => c.Name == one.Card);
        Assert.Throws<RefusedException>(() => Night.Redeem(x.Id, one.Id));
        var again = Enumerable.Range(0, 14).Select(n => Night.Spoils(x.Id, "dimity", 1)).ToList();
        Assert.Equal(two.Card, Assert.Single(again, s => s.Again).Card);
        Assert.Empty(Night.AllPawned(x.Id));
    }

    [Fact]
    public void A_night_gives_so_much_and_no_more_and_only_what_is_out()
    {
        var x = Begin();
        var stars = Enumerable.Range(0, 7).Select(_ => Night.Find(x.Id, "star", 3)).ToList();
        Assert.Equal(5, stars.Count(s => s.Card is not null && s.Coins > 0));
        Assert.All(stars.Where(s => s.Card is not null), s => Assert.True(cards.Calendar.IsOut(s.Card, 0), s.Card));
        Assert.NotNull(Night.Find(x.Id, "star", 4).Card);
        Assert.Throws<RefusedException>(() => Night.Find(x.Id, "lotus", 3));
    }

    [Fact]
    public void A_bed_costs_a_few_coins_and_nobody_is_turned_away()
    {
        var x = Begin();
        Assert.Equal((NightModule.Bed, x.Coins - NightModule.Bed), Night.Sleep(x.Id) is var s ? (s.Coins, s.Player.Coins) : default);
        cards.Store.Together(w => w.Execute("update WorldPlayer set Coins = 7 where PlayerId = @Id", new { x.Id }));
        Assert.Equal((0, 7), Night.Sleep(x.Id) is var t ? (t.Coins, t.Player.Coins) : default);
        Assert.Equal((7, 0), Night.Faint(x.Id) is var u ? (u.Coins, u.Player.Coins) : default);
    }

    [Fact]
    public void What_a_robber_held_as_the_game_was_left_is_back_when_it_is_opened()
    {
        var x = Begin();
        Night.Rob(x.Id, "hush", "card");
        Night.Rob(x.Id, "crumpet", "coins");
        var now = Night.Open(x.Id).Player;
        Assert.Equal((x.Coins, x.Cards.Sum(c => c.Count)), (now.Coins, now.Cards.Sum(c => c.Count)));
    }
}
