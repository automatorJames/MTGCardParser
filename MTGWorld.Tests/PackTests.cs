using Microsoft.Extensions.DependencyInjection;
using MTGWorld.Server;
using Xunit;
using Xunit.Abstractions;

namespace MTGWorld.Tests;

[Collection(WithCards.Name)]
public sealed class PackTests(Cards cards, ITestOutputHelper output)
{
    readonly Calendar _calendar = new(cards.Pool, whole: true);
    Market _prices;
    /// <summary>The prices with every set out, those that aren't ready among them.</summary>
    Market Prices => _prices ??= new(() => cards.Market.Values, _calendar, cards.Pool.Card);

    [Fact]
    public void A_pack_has_as_many_cards_from_each_sheet_as_it_had_and_none_twice()
    {
        foreach (var set in _calendar.Sets.Where(x => x.Layouts is null))
        {
            Assert.Equal(set.Code switch { "arn" or "atq" or "drk" or "fem" or "hml" => (6, 2, 0), "all" => (8, 3, 1), _ => (11, 3, 1) }, (set.Booster.Commons, set.Booster.Uncommons, set.Booster.Rares));
            Assert.Equal(Pack.IsSmall(set), set.Booster.Count == 8);
            // Whatever is in the set is on one of its sheets.
            Assert.Equal(set.Cards.SelectMany(x => x).Order(), set.Sheets.SelectMany(x => x).Select(x => x.Name).Where(x => !Starters.IsFree(x)).Distinct().Order());
            for (var seed = 0; seed < 100; seed++)
            {
                var pack = Pack.Open(set, new Random(seed));
                var cut = pack.Where(x => !Starters.IsFree(x.Name)).ToList();
                Assert.Equal((set.Booster.Count, cut.Count), (pack.Count, cut.Select(x => x.Name).Distinct().Count()));
                Assert.All(cut, x => Assert.Equal((x.Rarity, set.Code), (_calendar.RarityIn(x.Name, set.Code), x.Set)));
                if (set.Balanced)
                    Assert.Equal(5, pack.Where(x => x.Rarity == 0).SelectMany(x => cards.Pool.Card(x.Name).Colors).Distinct().Count());
                Assert.All(Pack.Open(set, Pack.Loose, new Random(seed)), x => Assert.False(Starters.IsFree(x.Name)));
            }
        }
    }

    /// <summary>The sets after Scourge: fifteen cards, or fourteen since the play boosters, by one of the layouts they had.</summary>
    [Fact]
    public void A_later_pack_is_put_together_as_it_was()
    {
        var later = _calendar.Sets.Where(x => x.Layouts is not null).ToList();
        Assert.Equal("mrd", later[0].Code);
        Assert.All(later, set =>
        {
            Assert.Equal(set.Released >= new DateOnly(2024, 2, 1) ? 14 : 15, set.Size);
            Assert.All(set.Layouts, x => Assert.Equal(set.Size, x.Slots.Sum(s => s.Count)));
            Assert.Equal(set.Cards.SelectMany(x => x).Order(), set.Layouts.SelectMany(x => x.Slots).SelectMany(x => x.Sheet).Select(x => x.Name).Where(x => !Starters.IsFree(x)).Distinct().Order());
            for (var seed = 0; seed < 100; seed++)
            {
                var pack = Pack.Open(set, new Random(seed));
                var cut = pack.Where(x => !Starters.IsFree(x.Name)).ToList();
                Assert.Equal((set.Size, cut.Count), (pack.Count, cut.Select(x => x.Name).Distinct().Count()));
                Assert.All(cut, x => Assert.Equal((x.Rarity, set.Code), (_calendar.RarityIn(x.Name, set.Code), x.Set)));
                Assert.Contains(cut, x => x.Rarity == 2);
            }
        });
        // In some packs of Reality Fracture two cards always come together, and no other slot may take one of them first.
        var pairs = _calendar.Set("fra");
        for (var seed = 0; seed < 5000; seed++)
            Assert.Equal(pairs.Size, Pack.Open(pairs, new Random(seed)).Select((x, i) => Starters.IsFree(x.Name) ? $"{i}" : x.Name).Distinct().Count());
        // One timeshifted card in every pack of Time Spiral; a mythic rare of Alara in one of eight, and each half as often as a rare.
        var shifted = _calendar.Set("tsp").Layouts[0].Slots.Single(x => x.Sheet.Any(c => c.Name == "Psionic Blast"));
        Assert.Equal((1, 121), (shifted.Count, shifted.Sheet.Count));
        var alara = _calendar.Set("ala").Layouts[0].Slots.Single(x => x.Sheet.Any(c => c.Name == "Sarkhan Vol")).Sheet;
        Assert.Equal(2 * alara.Single(x => x.Name == "Sarkhan Vol").Copies, alara.Single(x => x.Name == "Ad Nauseam").Copies);
    }

    [Fact]
    public void Cards_turn_up_as_often_as_they_stood_on_their_sheets()
    {
        const int Packs = 20000;
        var chance = new Random(1);
        Dictionary<string, double> Opened(string code)
        {
            var packs = Enumerable.Range(0, Packs).SelectMany(_ => Pack.Open(_calendar.Set(code), chance)).ToList();
            Assert.InRange(packs.Where(x => !Starters.IsFree(x.Name)).Average(x => x.Foil ? 1.0 : 0), Condition.Foils ? 0.022 : 0, Condition.Foils ? 0.028 : 0);
            return packs.GroupBy(x => x.Name).ToDictionary(x => x.Key, x => (double)x.Count() / Packs);
        }
        var nights = Opened("arn");
        // Eleven, five, four and one of the 121 places on the sheet of commons, and three and two on the other. (A card on it eleven times would lie in a pack twice, now and then.)
        Assert.InRange(nights["Desert"], 0.4, 6 * 11 / 121.0);
        Assert.InRange(nights["Mountain"], 6 / 121.0 * 0.85, 6 / 121.0 * 1.15);
        Assert.InRange(nights["Juzám Djinn"], 2 * 2 / 121.0 * 0.85, 2 * 2 / 121.0 * 1.15);
        Assert.InRange(nights["Serendib Efreet"] , 2 * 2 / 121.0 * 0.85, 2 * 2 / 121.0 * 1.15);
        // The most powerful cards of all came as often as any other rare, and more than a third of the commons were lands.
        var alpha = Opened("lea");
        Assert.InRange(alpha["Black Lotus"], 1 / 121.0 * 0.75, 1 / 121.0 * 1.25);
        Assert.InRange(Starters.Basics.Sum(x => alpha[x]), 4.6, 5.4);
    }

    [Fact]
    public void A_pack_costs_less_than_its_cards_and_more_than_they_bring()
    {
        foreach (var set in _calendar.Sets)
        {
            var (worth, price) = (Pack.Worth(set, Prices), Pack.Price(set, Prices));
            var chance = new Random(9);
            var sums = Enumerable.Range(0, 3000).Select(_ => Pack.Open(set, chance).Sum(x => Prices.Of(x.Name)?.Price ?? 0)).Order().ToList();
            output.WriteLine($"{set.Name,-18} worth {worth:F0}, opened {sums.Average():F0}, half of them under {sums[1500]}, a tenth over {sums[2700]}; price {price}; draft {Mix.Of(set, _calendar).Fee(Prices)}");
            Assert.InRange(sums.Average() / worth, 0.9, 1.1);
            Assert.InRange(price, worth * Pack.Share, worth * Pack.Share + 5);
            // Every card carried to whichever of twelve towns gives most for it that day, in six worlds: still a loss, and so are loose cards.
            var released = _calendar.Sets.ToList().IndexOf(set);
            double Brings(Func<Random, IEnumerable<PackCard>> open) => Enumerable.Range(1, 6).Average(seed =>
            {
                var towns = Enumerable.Range(0, 12).Select(i => (Place: new Place(seed, 18 + i, i % 6 == 5 ? 8 : i % 6, 3 * seed, released), Terms: Terms.Of(seed, 18 + i, i % 6 == 5 ? 8 : i % 6))).ToList();
                return Enumerable.Range(0, 60).Average(n => open(new Random(seed * 1000 + n)).Where(x => !Starters.IsFree(x.Name)).Sum(x => towns.Max(t => Terms.Gives(Prices.Here(t.Place, x.Name, x.Set, 0, x.Foil), t.Terms.Taste.Likes(cards.Pool.Card(x.Name))))));
            });
            var brings = Brings(x => Pack.Open(set, x));
            output.WriteLine($"{set.Name,-18} brings {brings:F0}, {100 * brings / price:F0}% of the price");
            Assert.True(brings < price, $"{set.Name}: {brings} {price}");
            var (loose, asked) = (Pack.Worth([(set, Pack.Loose)], Prices), Pack.LoosePrice(set, Prices));
            output.WriteLine($"{set.Name,-18} three loose cards worth {loose:F0}, price {asked}");
            Assert.InRange(asked, loose * Pack.Share, price / 2.0);
            Assert.True(Brings(x => Pack.Open(set, Pack.Loose, x)) < asked, set.Name);
        }
    }
}
