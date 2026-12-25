using Microsoft.Extensions.DependencyInjection;
using MTGWorld.Server;
using Xunit;
using Xunit.Abstractions;

namespace MTGWorld.Tests;

[Collection(WithCards.Name)]
public sealed class PackTests(Cards cards, ITestOutputHelper output)
{
    readonly Calendar _calendar = cards.Services.GetRequiredService<Calendar>();

    [Fact]
    public void A_pack_is_fifteen_cards_by_rarity_or_eight_of_an_early_set_and_none_twice()
    {
        foreach (var set in _calendar.Sets)
            for (var seed = 0; seed < 100; seed++)
            {
                var pack = Pack.Open(set, new Random(seed), cards.Market);
                Assert.Equal(pack.Count, pack.Select(x => x.Name).Distinct().Count());
                Assert.All(pack, x => Assert.Equal((x.Rarity, set.Code), (_calendar.RarityIn(x.Name, set.Code), x.Set)));
                var by = Enumerable.Range(0, 3).Select(r => pack.Count(x => x.Rarity == r)).ToArray();
                if (set.Code is "arn" or "atq" or "drk" or "fem")
                    Assert.Equal((8, 6), (pack.Count, by[0]));
                else
                    Assert.Equal([11, 3, 1], by);
            }
    }

    [Fact]
    public void One_card_in_forty_shines_and_the_eights_have_a_rare_more_often_than_not_seldom()
    {
        var chance = new Random(1);
        var packs = Enumerable.Range(0, 4000).Select(_ => Pack.Open(_calendar.Set("arn"), chance, cards.Market)).ToList();
        Assert.InRange(packs.SelectMany(x => x).Average(x => x.Foil ? 1.0 : 0), 0.02, 0.03);
        Assert.InRange(packs.Average(x => x.Any(c => c.Rarity == 2) ? 1.0 : 0), 0.46, 0.56);
    }

    [Fact]
    public void A_pack_costs_a_little_more_than_it_is_worth_on_the_average()
    {
        foreach (var set in _calendar.Sets)
        {
            var (worth, price) = (Pack.Worth(set, cards.Market), Pack.Price(set, cards.Market));
            var chance = new Random(9);
            var sums = Enumerable.Range(0, 3000).Select(_ => Pack.Open(set, chance, cards.Market).Sum(x => cards.Market.Of(x.Name).Price)).Order().ToList();
            output.WriteLine($"{set.Name,-18} worth {worth:F0}, opened {sums.Average():F0}, half of them under {sums[1500]}, a tenth over {sums[2700]}; price {price}; draft {Mix.Of(set, _calendar).Fee(cards.Market)}");
            Assert.InRange(sums.Average() / worth, 0.9, 1.1);
            Assert.InRange(price, worth * 1.1, worth * 1.12 + 5);
            // Sold again at once, it is a loss, and so are loose cards.
            Assert.True(worth / 2 < price);
            var (loose, asked) = (Pack.Worth([(set, Pack.Loose)], cards.Market), Pack.LoosePrice(set, cards.Market));
            output.WriteLine($"{set.Name,-18} three loose cards worth {loose:F0}, price {asked}");
            Assert.InRange(asked, loose, price / 2.0);
        }
    }
}
