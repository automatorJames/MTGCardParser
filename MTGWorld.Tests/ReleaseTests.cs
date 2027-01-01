using Microsoft.Extensions.DependencyInjection;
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
        var x = cards.Begin(color, 7);
        _begun.Add(x.Id);
        return x;
    }

    public void Dispose()
    {
        foreach (var id in _begun)
            Assert.True(cards.Store.End(id));
    }

    /// <summary>The latest set there is, by its place.</summary>
    int Last => cards.Calendar.Sets.Count - 1;
    int? First(string card) => cards.Calendar.FirstSet(card)?.Index;

    [Fact]
    public void The_sets_are_in_the_order_they_came_out()
    {
        Assert.Equal(Calendar.Last, cards.Calendar.Sets[Last].Code);
        Assert.Equal(("lea", "The Dark", "scg"), (cards.Calendar.Sets[0].Code, cards.Calendar.Sets[4].Name, cards.Calendar.Sets[29].Code));
        Assert.Equal((0, 1, 6, (int?)null), (First("Craw Wurm"), First("Juzám Djinn"), First("Balduvian Barbarians"), First("A Card of No Set")));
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
        for (var n = 1; n < Last; n++)
            cards.Game.Release(x.Id);
        Assert.Throws<RefusedException>(() => cards.Game.Release(x.Id));
        Assert.Contains(cards.Game.Shop(x.Id, 3, 1).Cards, c => c.Set != "lea");
        Assert.Equal(Last, cards.Game.Open(x.Id).Released);
    }

    [Fact]
    public void The_calendar_can_be_put_at_any_set_forward_and_back_and_what_is_for_sale_follows()
    {
        var x = Begin();
        var night = cards.Services.GetRequiredService<MarketModule>();
        var boards = cards.Services.GetRequiredService<BountyModule>();
        var stores = cards.Services.GetRequiredService<StoresModule>().Stores;
        var before = x.Cards.Sum(c => c.Count);
        void Follows(int released)
        {
            var now = cards.Game.Turn(x.Id, released);
            Assert.Equal((released, before, x.Coins), (now.Released, now.Cards.Sum(c => c.Count), now.Coins));
            Assert.Equal(released, cards.Game.Open(x.Id).Released);
            Assert.All(cards.Game.Shop(x.Id, 3, 1).Cards, c => Assert.True(cards.Calendar.IsOut(c.Name, released), c.Name));
            Assert.All(cards.Store.Together(w => w.Query<string>("select Prize from WorldDungeon where PlayerId = @Id and Beaten is null", new { x.Id })), p => Assert.True(Out(p, released), p));
            stores.View(x.Id, 3, 1, 4, 1, []);
            var glass = cards.Store.Together(w => w.Single<string>("select json_query(Json, '$.glass') from WorldTownStore where PlayerId = @Id", new { x.Id }));
            Assert.True(glass is null || Out(glass, released), glass);
            // The way to the next set begins anew.
            var stir = cards.Store.Together(w => w.State(x.Id, Stir.Key));
            Assert.Equal("0", stir);
        }
        Follows(20);
        Follows(2);
        Follows(0);
        Follows(Last);
        // The same set again is nothing, and there is none beyond the last. It gives nothing, as a set that comes out does.
        cards.Game.Turn(x.Id, Last);
        Assert.Equal((4, 0), (cards.Ledger.Count(x.Id, "turned"), cards.Ledger.Count(x.Id, "release")));
        Assert.Throws<RefusedException>(() => cards.Game.Turn(x.Id, Last + 1));
        Assert.Throws<RefusedException>(() => cards.Game.Turn(x.Id, -1));
        cards.Game.Turn(x.Id, 4);
        Assert.Equal(5, cards.Game.Release(x.Id).Released);

        bool Out(string json, int released) => System.Text.Json.JsonDocument.Parse(json).RootElement is var p && Names(p).All(n => cards.Calendar.IsOut(n, released));
        static IEnumerable<string> Names(System.Text.Json.JsonElement x) => x.ValueKind switch
        {
            System.Text.Json.JsonValueKind.Object => x.EnumerateObject().SelectMany(p => p.Name is "name" or "card" && p.Value.ValueKind == System.Text.Json.JsonValueKind.String ? [p.Value.GetString()] : Names(p.Value)),
            System.Text.Json.JsonValueKind.Array => x.EnumerateArray().SelectMany(Names),
            _ => [],
        };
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
