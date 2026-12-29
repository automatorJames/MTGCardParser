using Microsoft.Extensions.DependencyInjection;
using MTGWorld.Server;
using Xunit;
using Xunit.Abstractions;

namespace MTGWorld.Tests;

/// <summary>Cards that are hard to come by turn up by chance, and nothing much is given away by it.</summary>
[Collection(WithCards.Name)]
public sealed class StrayTests(Cards cards, ITestOutputHelper output) : IDisposable
{
    readonly List<int> _begun = [];
    readonly Calendar _calendar = cards.Services.GetRequiredService<Calendar>();
    readonly Strays _strays = cards.Services.GetRequiredService<Strays>();

    int Begin(int sets = 0)
    {
        var x = cards.Game.Begin(4, 7).Id;
        _begun.Add(x);
        for (var n = 0; n < sets; n++)
            cards.Game.Release(x);
        return x;
    }

    public void Dispose()
    {
        cards.Services.GetRequiredService<PocketModule>().Often = 0;
        foreach (var id in _begun)
            cards.Store.End(id);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(20)]
    public void One_is_missing_out_cheap_and_seldom_played(int released)
    {
        var x = Begin(released);
        var (chance, latest, played, usual) = (new Random(3), 0, 0, 0);
        const int Times = 150;
        cards.Store.Together(w =>
        {
            for (var n = 0; n < Times; n++)
            {
                var rarity = n % 3;
                var stray = _strays.Missing(w, x, chance, rarity);
                Assert.True(_calendar.IndexOf(stray.Set) <= released && _calendar.RarityIn(stray.Name, stray.Set) is not null, stray.ToString());
                Assert.DoesNotContain(w.Copies(x, stray.Name), c => _calendar.IndexOf(c.Set) == _calendar.IndexOf(stray.Set));
                Assert.InRange(cards.Market.Of(stray.Name).Price, 1, Strays.Dearest[rarity]);
                latest += _calendar.IndexOf(stray.Set) == released ? 1 : 0;
                played += _strays.PlayedBy(stray.Name, released);
                usual += _strays.PlayedBy(cards.Market.Draw(chance, rarity, released).Name, released);
            }
        });
        output.WriteLine($"{latest} of {Times} are of the latest set; decks that play one: {played / (double)Times:0.00}, and any card {usual / (double)Times:0.00}");
        Assert.True(latest > Times / 2);
        Assert.True(played < usual * 0.7, $"{played} and {usual}");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    public void What_is_found_is_worth_no_more_than_it_was(int released)
    {
        var x = Begin(released);
        var chance = new Random(5);
        for (var rarity = 0; rarity < 3; rarity++)
        {
            double Mean(Func<string> one) => Enumerable.Range(0, 400).Average(_ => cards.Market.Of(one()).Price);
            var (was, now) = cards.Store.Together(w => (Mean(() => cards.Market.Draw(chance, rarity, released).Name), Mean(() => _strays.Find(w, x, chance, rarity, cards.Store.Printings).Name)));
            output.WriteLine($"{Market.Grades[0].Name} {released}/{rarity}: {was:0.0} before, {now:0.0} now");
            Assert.InRange(now, was * 0.35, was * 1.25);
        }
    }

    [Fact]
    public void Somebody_beaten_on_the_road_has_one_in_their_pocket_now_and_then_and_others_never()
    {
        var x = Begin();
        void Won(string rival, string kind, int ante) => cards.Store.Together(w => w.Deed(x, "duel", rival, 1, new { won = true, ante, foe = rival, kind }));
        var module = cards.Services.GetRequiredService<PocketModule>();
        module.Often = 0.2;
        PocketView Last() => (PocketView)module.View(x);
        for (var n = 0; n < 40; n++)
        {
            Won("Craw Wurm", Balance.Guardian, n);
            Won("somebody at the hall", Balance.Road, n);
        }
        Assert.Null(Last());
        var had = 0;
        for (var n = 100; n < 200; n++)
        {
            Won("Craw Wurm", Balance.Road, n);
            had += Last()?.Ante == n ? 1 : 0;
        }
        Assert.InRange(had, 6, 38);
        var last = Last();
        Assert.Contains(cards.Game.Open(x).Cards.Single(c => c.Name == last.Card).Copies, c => c.Id == last.Copy && c.How == "pocket" && c.From == "Craw Wurm");
    }

    [Fact]
    public void Whoever_has_everything_finds_what_anybody_would()
    {
        var x = Begin();
        cards.Store.Together(w =>
        {
            foreach (var name in _calendar.Sets[0].Cards.SelectMany(c => c))
                w.Execute("insert WorldCopy (PlayerId, Name, [Set], Foil, Fake, Wear, How, Got) values (@x, @name, 'lea', 0, 0, 0, 'found', sysutcdatetime())", new { x, name });
            Assert.Null(_strays.Missing(w, x, new Random(1), 0));
            Assert.NotNull(_strays.Find(w, x, new Random(1), 0, cards.Store.Printings));
        });
    }
}
