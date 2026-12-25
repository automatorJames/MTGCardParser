using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

/// <summary>Sets come out one by one, and nothing in a game is of one that hasn't.</summary>
[Collection(WithCards.Name)]
public sealed class ReleaseTests(Cards cards) : IDisposable
{
    readonly List<int> _begun = [];

    PlayerView Begin(int color = 4)
    {
        var x = cards.Game.Begin(color, 7);
        _begun.Add(x.Id);
        return x;
    }

    public void Dispose()
    {
        foreach (var id in _begun)
            Assert.True(cards.Store.End(id));
    }

    int? First(string card) => cards.Calendar.FirstSet(card)?.Index;

    [Fact]
    public void There_are_thirty_sets_in_the_order_they_came_out()
    {
        Assert.Equal(30, cards.Calendar.Sets.Count);
        Assert.Equal(("lea", "The Dark", "scg"), (cards.Calendar.Sets[0].Code, cards.Calendar.Sets[4].Name, cards.Calendar.Sets[29].Code));
        Assert.Equal((0, 1, 6, (int?)null), (First("Craw Wurm"), First("Juzám Djinn"), First("Balduvian Barbarians"), First("Tarmogoyf")));
        Assert.True(cards.Calendar.IsOut("Juzám Djinn", 1) && !cards.Calendar.IsOut("Juzám Djinn", 0) && !cards.Calendar.IsOut("Tarmogoyf", 29));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(6)]
    [InlineData(29)]
    public void Shops_finds_and_packs_hold_to_what_is_out(int released)
    {
        for (var seed = 0; seed < 40; seed++)
        {
            var chance = new Random(seed);
            foreach (var grade in new[] { 0, 1, 2 })
            {
                var stock = cards.Market.Stock(chance, grade, released, cards.Store.Printings);
                Assert.Equal(Market.Grades[grade].Shelves.Sum(), stock.Count);
                Assert.All(stock, x =>
                {
                    Assert.True(cards.Calendar.IsOut(x.Name, released), x.Name);
                    Assert.InRange(cards.Calendar.Sets.Single(s => s.Code == x.Set).Index, 0, released);
                });
            }
            for (var rarity = 0; rarity < 4; rarity++)
                Assert.True(cards.Calendar.IsOut(cards.Market.Loot(chance, rarity, released).Card, released));
        }
    }

    [Fact]
    public void A_set_comes_out_with_new_cards_in_the_shops()
    {
        var x = Begin();
        Assert.All(cards.Game.Shop(x.Id, 3, 1).Cards, c => Assert.Equal("lea", c.Set));
        var now = cards.Game.Release(x.Id);
        Assert.Equal(1, now.Released);
        Assert.Equal((1, "arabian"), (cards.Ledger.Count(x.Id, "release"), cards.Ledger.First(x.Id, "release").Subject));
        for (var n = 1; n < 29; n++)
            cards.Game.Release(x.Id);
        Assert.Throws<RefusedException>(() => cards.Game.Release(x.Id));
        Assert.Contains(cards.Game.Shop(x.Id, 3, 1).Cards, c => c.Set != "lea");
        Assert.Equal(29, cards.Game.Open(x.Id).Released);
    }

    [Fact]
    public void A_copy_is_of_the_givers_set_or_the_latest_that_is_out()
    {
        // Alpha has it, and Ice Age.
        var printings = cards.Store.Printings;
        Assert.Equal(("lea", "ice", "lea"), (printings.Of("Giant Growth", 5), printings.Of("Giant Growth", 6), printings.Of("Giant Growth", 6, cards.Calendar.Sets[0])));
        Assert.Equal("arn", printings.Of("Juzám Djinn", 0));
        Assert.False(string.IsNullOrEmpty(printings.Of("Tarmogoyf", 6)));
        Assert.Equal(["ice", "lea"], Enumerable.Range(0, 50).Select(x => printings.Any(new Random(x), "Giant Growth", 6)).Distinct().Order());
    }
}
