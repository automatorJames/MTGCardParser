using MTGWorld.Server;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MTGWorld.Tests;

/// <summary>What is in the things that can be broken, and the feather, as far as they are the server's.</summary>
[Collection(WithCards.Name)]
public sealed class MarvelTests(Cards cards) : IDisposable
{
    readonly List<int> _begun = [];
    Marvels Marvels => cards.Services.GetRequiredService<Marvels>();

    int Begin()
    {
        var x = cards.Game.Begin(4, 7);
        _begun.Add(x.Id);
        return x.Id;
    }

    public void Dispose()
    {
        foreach (var id in _begun)
            Assert.True(cards.Store.End(id));
    }

    [Fact]
    public void Breaking_everything_there_is_fills_no_purse()
    {
        var x = Begin();
        var before = cards.Store.Player(x).Coins;
        var chance = new Random(5);
        var got = Enumerable.Range(0, 150).Select(_ => Marvels.Smash(x, new("crate"), chance)).ToList();
        // All of it within a few seconds, and so within one day.
        Assert.Equal(Marvels.Purses, got.Count(s => s.What == "coins"));
        Assert.True(got.Count(s => s.What is "card") <= 1);
        Assert.True(got.Count(s => s.What == "splendid") <= 1);
        Assert.InRange(cards.Store.Player(x).Coins - before, Marvels.Purses, Marvels.Purses * Marvels.MostCoins);
        Assert.Equal(before + got.Sum(s => s.Coins), cards.Store.Player(x).Coins);
        Assert.All(got.Where(s => s.Card is not null), s => Assert.Contains(got[^1].Player.Cards, c => c.Name == s.Card));
    }

    [Fact]
    public void Mostly_there_is_nothing_in_them()
    {
        var chance = new Random(3);
        var all = Enumerable.Range(0, 20000).Select(_ => Marvels.Inside(chance, 0, true, true)).CountBy(x => x).ToDictionary();
        Assert.InRange(all["nothing"], 15500, 17500);
        Assert.InRange(all["card"], 200, 400);
        Assert.InRange(all["splendid"], 10, 60);
        Assert.DoesNotContain(Enumerable.Range(0, 20000).Select(_ => Marvels.Inside(chance, Marvels.Purses, false, false)), x => x is "coins" or "card" or "splendid");
    }

    [Fact]
    public void Only_what_can_be_broken_has_something_in_it() => Assert.Throws<RefusedException>(() => Marvels.Smash(Begin(), new("anvil"), new Random(1)));

    [Fact]
    public void The_bird_brings_its_card_once_in_a_game()
    {
        var x = Begin();
        Assert.Equal(Marvels.Bird, Marvels.Feather(x, new Random(1)).Card);
        var after = Marvels.Feather(x, new Random(2));
        Assert.Null(after.Card);
        Assert.Single(after.Player.Cards, c => c.Name == Marvels.Bird);
    }
}
