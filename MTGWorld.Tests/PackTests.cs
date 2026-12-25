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
    public void A_pack_costs_less_than_its_cards_and_more_than_they_bring()
    {
        foreach (var set in _calendar.Sets)
        {
            var (worth, price) = (Pack.Worth(set, cards.Market), Pack.Price(set, cards.Market));
            var chance = new Random(9);
            var sums = Enumerable.Range(0, 3000).Select(_ => Pack.Open(set, chance, cards.Market).Sum(x => cards.Market.Of(x.Name).Price)).Order().ToList();
            output.WriteLine($"{set.Name,-18} worth {worth:F0}, opened {sums.Average():F0}, half of them under {sums[1500]}, a tenth over {sums[2700]}; price {price}; draft {Mix.Of(set, _calendar).Fee(cards.Market)}");
            Assert.InRange(sums.Average() / worth, 0.9, 1.1);
            Assert.InRange(price, worth * Pack.Share, worth * Pack.Share + 5);
            // Every card carried to whichever of twelve towns gives most for it that day, in six worlds: still a loss, and so are loose cards.
            var released = _calendar.Sets.ToList().IndexOf(set);
            double Brings(Func<Random, IEnumerable<PackCard>> open) => Enumerable.Range(1, 6).Average(seed =>
            {
                var towns = Enumerable.Range(0, 12).Select(i => (Place: new Place(seed, 18 + i, i % 6 == 5 ? 8 : i % 6, 3 * seed, released), Terms: Terms.Of(seed, 18 + i, i % 6 == 5 ? 8 : i % 6))).ToList();
                return Enumerable.Range(0, 60).Average(n => open(new Random(seed * 1000 + n)).Sum(x => towns.Max(t => Terms.Gives(cards.Market.Here(t.Place, x.Name, x.Set, 0, x.Foil), t.Terms.Taste.Likes(cards.Pool.Card(x.Name))))));
            });
            var brings = Brings(x => Pack.Open(set, x, cards.Market));
            output.WriteLine($"{set.Name,-18} brings {brings:F0}, {100 * brings / price:F0}% of the price");
            Assert.True(brings < price, $"{set.Name}: {brings} {price}");
            var (loose, asked) = (Pack.Worth([(set, Pack.Loose)], cards.Market), Pack.LoosePrice(set, cards.Market));
            output.WriteLine($"{set.Name,-18} three loose cards worth {loose:F0}, price {asked}");
            Assert.InRange(asked, loose * Pack.Share, price / 2.0);
            Assert.True(Brings(x => Pack.Open([(set, Pack.Loose)], x, cards.Market)) < asked, set.Name);
        }
    }
}
