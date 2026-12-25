using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using MTGWorld.Server;
using Xunit;
using Xunit.Abstractions;

namespace MTGWorld.Tests;

/// <summary>Cards that somebody hid out in the land.</summary>
[Collection(WithCards.Name)]
public sealed class CacheTests(Cards cards, ITestOutputHelper output) : IDisposable
{
    readonly List<int> _begun = [];
    readonly CachesModule _caches = cards.Services.GetRequiredService<CachesModule>();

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

    [Fact]
    public void One_is_emptied_once_and_the_card_knows_whose_it_was()
    {
        var x = Begin();
        const string from = "the tin Alda the Baker of Thornwick hid, to tease Bram of Dale";
        var got = _caches.Open(x.Id, new("0/3", from), new Random(5));
        Assert.InRange(got.Cards.Count, 1, 3);
        Assert.InRange(got.Coins, 3, 10);
        Assert.Equal(x.Coins + got.Coins, got.Player.Coins);
        var had = cards.Store.Copies(x.Id);
        foreach (var c in got.Cards)
            Assert.Contains(had, y => y.Id == c.Copy && y.Name == c.Name && y.How == "found" && y.From == from && y.Wear is >= 5 and < 40 && y.Foil == c.Foil);
        var again = _caches.Open(x.Id, new("0/3", from), new Random(6));
        Assert.Empty(again.Cards);
        Assert.Equal((0, got.Player.Coins, had.Count), (again.Coins, again.Player.Coins, cards.Store.Copies(x.Id).Count));
        Assert.Contains("\"0/3\"", System.Text.Json.JsonSerializer.Serialize(again.Player.Parts["caches"], WorldStore.Json));
    }

    [Fact]
    public void There_are_so_many_and_no_more_and_those_of_a_set_only_once_it_is_out()
    {
        var x = Begin();
        foreach (var id in new[] { null, "", "0", "0/20", "0/-1", "0/03", "1/2", "-1/0", "nook/", "nook/nothing", "stones/3", "0/1/2", "chest" })
        {
            Assert.Null(CachesModule.Since(id));
            Assert.Throws<RefusedException>(() => _caches.Open(x.Id, new(id, null), new Random(1)));
        }
        Assert.Equal((0, 0, 1, 29), (CachesModule.Since("0/19"), CachesModule.Since("nook/whale"), CachesModule.Since("1/1"), CachesModule.Since("29/0")));
        Assert.Throws<RefusedException>(() => _caches.Open(x.Id, new("1/0", null), new Random(1)));
        cards.Store.Together(w => w.Release(x.Id));
        var got = _caches.Open(x.Id, new("1/0", new string('x', 101)), new Random(1));
        Assert.NotEmpty(got.Cards);
        Assert.Equal("a hiding place", cards.Store.Copies(x.Id).First(y => y.Id == got.Cards[0].Copy).From);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    [InlineData(20)]
    public void One_is_worth_more_than_a_duel_costs_and_less_than_a_few_of_them_bring(int released)
    {
        var chance = new Random(11);
        var out_ = CachesModule.Nooks.Select(x => $"nook/{x}").Concat(Enumerable.Range(0, released + 1).SelectMany(s => Enumerable.Range(0, s == 0 ? CachesModule.First : CachesModule.More).Select(n => $"{s}/{n}"))).ToList();
        int Worth(Hidden x) => x.Coins + x.Cards.Sum(c => Market.Of(c.Name).Price);
        var all = Enumerable.Range(0, 40).SelectMany(_ => out_.Select(id => (id, Got: _caches.Draw(chance, id, released, null, new HashSet<string>())))).ToList();
        foreach (var (id, got) in all)
        {
            Assert.InRange(got.Cards.Count, 1, 3);
            Assert.All(got.Cards, c => Assert.True(cards.Calendar.IsOut(c.Name, released) && Market.Of(c.Name).Price < Server.Market.Precious));
        }
        var mean = all.Average(x => Worth(x.Got));
        output.WriteLine($"{released}: {out_.Count} of them, {mean:0} each at the shops' prices, half of them under {all.Select(x => Worth(x.Got)).Order().ElementAt(all.Count / 2)}; {all.Average(x => x.Got.Cards.Count):0.00} cards; in a nook {all.Where(x => x.id[0] == 'n').Average(x => Worth(x.Got)):0}");
        // What a lost duel costs is a card off the top of a deck, most often a common; what a won one brings is 18 to 80 coins, and a card.
        Assert.InRange(mean, 20, 110);
        // Of what the player lacks, if there is any of it to be had.
        var has = all.SelectMany(x => x.Got.Cards.Select(c => c.Name)).Distinct().Where((_, i) => i % 2 == 0).ToHashSet();
        double New(IReadOnlySet<string> of) => Enumerable.Range(0, 600).SelectMany(i => _caches.Draw(chance, out_[i % out_.Count], released, null, of).Cards).Average(c => has.Contains(c.Name) ? 0.0 : 1);
        Assert.True(New(has) > New(new HashSet<string>()) + 0.15);
    }

    Market Market => cards.Market;

    /// <summary>What is where is the client's: it has as many of them, and the same nooks.</summary>
    [Fact]
    public void The_client_hides_as_many()
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "MTGCardParser.sln")))
            root = Path.GetDirectoryName(root);
        string Read(string name) => File.ReadAllText(Path.Combine(root, "MTGWorld.Client", "src", "world", "nooks", name));
        Assert.Contains($"FIRST = {CachesModule.First}, MORE = {CachesModule.More}", Read("hides.ts"));
        Assert.Equal(CachesModule.Nooks, Regex.Matches(Read("lay.ts"), @"\bkey: '(\w+)'").Select(x => x.Groups[1].Value));
    }
}
