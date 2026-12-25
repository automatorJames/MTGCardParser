using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

[Collection(WithCards.Name)]
public sealed class MarketTests(Cards cards)
{
    int Price(string name) => cards.Market.Of(name).Price;

    [Theory]
    [InlineData("Black Lotus", "Tarmogoyf")]
    [InlineData("Swords to Plowshares", "Terror")]
    [InlineData("Lightning Bolt", "Shock")]
    [InlineData("Counterspell", "Cancel")]
    [InlineData("Serra Angel", "Air Elemental")]
    [InlineData("Llanowar Elves", "Craw Wurm")]
    [InlineData("Wrath of God", "Shivan Dragon")]
    public void The_stronger_card_costs_more(string better, string worse) => Assert.True(Price(better) > Price(worse), $"{better} {Price(better)}, {worse} {Price(worse)}");

    [Fact]
    public void A_shop_never_gives_as_much_as_it_asks_and_never_nothing()
    {
        Assert.True(cards.Market.Values.Count > 30000);
        foreach (var x in cards.Market.Values.Where(x => x.Price > 0))
            Assert.InRange(Market.Gives(x), 1, Market.Asks(x) - 1);
    }

    [Fact]
    public void Every_card_drawn_by_chance_is_of_the_rarity_asked_for_and_can_be_played()
    {
        for (var seed = 0; seed < 200; seed++)
        {
            var drawn = cards.Market.Draw(new Random(seed), Starters.Extras, 0, Starters.Dearest);
            Assert.Equal(14, drawn.Distinct().Count());
            Assert.Equal(Starters.Extras, Enumerable.Range(0, 3).Select(r => drawn.Count(x => cards.Market.Of(x).Rarity == r)));
            Assert.All(drawn, x => { Assert.False(cards.Market.Of(x).Joke); Assert.Empty(cards.Pool.Problems([new(x, 1)], [])); });
        }
    }

    [Fact]
    public void The_most_powerful_cards_turn_up_seldom_but_they_do()
    {
        var found = Enumerable.Range(0, 4000).Select(seed => cards.Market.Loot(new Random(seed), 2, 0).Card).Count(x => Price(x) >= 1500);
        Assert.InRange(found / 4000.0, 0.005, 0.025);
    }

    [Fact]
    public void The_random_cards_come_from_every_color()
    {
        var colors = Enumerable.Range(0, 40).SelectMany(seed => cards.Market.Draw(new Random(seed), Starters.Extras, 0, Starters.Dearest)).SelectMany(x => cards.Pool.Card(x).Colors is { Count: > 0 } c ? c : ["C"]).GroupBy(x => x).ToDictionary(x => x.Key, x => x.Count());
        Assert.All(new[] { "W", "U", "B", "R", "G", "C" }, c => Assert.True(colors[c] > 30, $"{c}: {colors[c]}"));
    }

    [Fact]
    public void A_better_shop_has_better_cards_and_none_has_many()
    {
        double Typical(int grade) => Enumerable.Range(0, 60).Average(seed => cards.Market.Stock(new Random(seed), grade, 6, cards.Store.Printings).Average(x => Price(x.Name)));
        for (var grade = 0; grade < 3; grade++)
            for (var seed = 0; seed < 60; seed++)
            {
                var stock = cards.Market.Stock(new Random(seed), grade, 6, cards.Store.Printings);
                Assert.Equal(Market.Grades[grade].Shelves.Sum(), stock.Count);
                Assert.InRange(stock.Count, 15, 21);
                Assert.All(stock, x => Assert.True(Price(x.Name) <= Market.Grades[grade].Dearest));
            }
        Assert.True(Typical(1) > Typical(0) * 1.4 && Typical(2) > Typical(1) * 1.8, $"{Typical(0):F0}, {Typical(1):F0}, {Typical(2):F0}");
    }

    [Theory]
    [InlineData(0, "W")]
    [InlineData(1, "U")]
    [InlineData(2, "B")]
    [InlineData(3, "R")]
    [InlineData(4, "G")]
    public void A_starting_deck_is_forty_cards_of_its_color_from_Alpha_and_Beta_with_one_rare(int color, string letter)
    {
        var deck = Starters.Deck(color);
        Assert.Equal(40, deck.Sum(x => x.Count));
        Assert.Empty(cards.Pool.Problems(deck, []));
        foreach (var x in deck.Select(x => cards.Pool.Card(x.Name)))
        {
            Assert.True(x.Sets.Contains("lea") || x.Sets.Contains("leb"), x.Name);
            Assert.Equal([letter], x.Types.Contains("Land") ? x.Identity : x.Colors);
        }
        // Rare as Alpha had it, which is how the cards are known.
        Assert.Equal(1, deck.Where(x => cards.Pool.Card(x.Name).Rarity is "rare" or "mythic").Sum(x => x.Count));
        // None is worth much more than another.
        Assert.InRange(cards.Market.Worth(deck.Select(x => new StockCard(x.Name, x.Count))), 300, 1400);
    }
}
