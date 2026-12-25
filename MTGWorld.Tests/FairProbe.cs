using MTGDuel.Server.Cards;
using Microsoft.Extensions.DependencyInjection;
using MTGWorld.Server;
using Xunit;
using Xunit.Abstractions;
namespace MTGWorld.Tests;
[Collection(WithCards.Name)]
public sealed class FairProbe(Cards cards, ITestOutputHelper output)
{
    [Fact]
    public void Probe()
    {
        var cal = cards.Services.GetRequiredService<Calendar>();
        var ratings = new Ratings(cards.Pool, cards.Services.GetRequiredService<CardCatalog>(), cards.Decks, cards.Market);
        var rows = cal.Sets.AsParallel().AsOrdered().Select(set =>
        {
            var mix = Mix.Of(set, cal);
            var w = mix.Packs.Sum(x => Pack.Worth(x, cards.Market));
            var towns = Enumerable.Range(0, 12).Select(i => (Place: new Place(7, 18 + i, i % 6 == 5 ? 8 : i % 6, 3, set.Index), Terms: Terms.Of(7, 18 + i, i % 6 == 5 ? 8 : i % 6))).ToList();
            int Best(PackCard x) => towns.Max(t => Terms.Gives(cards.Market.Here(t.Place, x.Name, x.Set, 0, x.Foil), t.Terms.Taste.Likes(cards.Pool.Card(x.Name))));
            var (g, s, f, fs, n) = (0.0, 0.0, 0.0, 0.0, 40);
            var honest = 0.0;
            for (var seed = 0; seed < n; seed++)
            {
                List<PackCard> Run(Func<Draft, string> pick)
                {
                    var d = Draft.Begin(mix, "x", 1, seed, cards.Market);
                    while (d.Phase == "picking") d.Take(pick(d), ratings);
                    return d.Table[0].Pool;
                }
                var pool = Run(d => d.Hands[0].MaxBy(x => Draft.Worth(x, cards.Market)).Name);
                g += pool.Sum(x => Draft.Worth(x, cards.Market)); s += pool.Sum(Best);
                f += pool.Take(15).Sum(x => Draft.Worth(x, cards.Market)); fs += pool.Take(15).Sum(Best);
                var ch = new Random(seed);
                honest += Run(d => d.Hands[0][Drafters.Choose(d.Hands[0], d.Table[0].Pool, Drafters.Townsfolk[3], ratings, ch)].Name).Sum(x => Draft.Worth(x, cards.Market));
            }
            return (set.Name, W: w, G: g / n / w, S: s / n / w, H: honest / n / w, F: fs / n / w);
        }).ToList();
        foreach (var r in rows) output.WriteLine($"{r.Name,-18} W {r.W,5:F0} greedy {r.G:F2} sold {r.S:F2} honest {r.H:F2} first pack sold {r.F:F2}");
        output.WriteLine($"mean greedy {rows.Average(r => r.G):F2} sold {rows.Average(r => r.S):F2} max {rows.Max(r => r.S):F2} honest {rows.Average(r => r.H):F2} first {rows.Average(r => r.F):F2}");
    }
}
