using Microsoft.Extensions.DependencyInjection;
using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

[Collection(WithCards.Name)]
public sealed class CalendarTests(Cards cards)
{
    readonly Calendar _calendar = cards.Services.GetRequiredService<Calendar>();

    [Fact]
    public void The_sets_come_out_in_the_order_they_did()
    {
        Assert.Equal(["Alpha", "Arabian Nights", "Antiquities", "Legends", "The Dark", "Fallen Empires", "Ice Age", "Homelands", "Alliances", "Mirage", "Visions", "Weatherlight", "Tempest", "Stronghold", "Exodus",
            "Urza's Saga", "Urza's Legacy", "Urza's Destiny", "Mercadian Masques", "Nemesis", "Prophecy", "Invasion", "Planeshift", "Apocalypse", "Odyssey", "Torment", "Judgment", "Onslaught", "Legions", "Scourge"], _calendar.Sets.Take(30).Select(x => x.Name));
        Assert.Equal(Calendar.Last, _calendar.Sets[^1].Code);
        Assert.Equal(_calendar.Sets.Select(x => x.Released).Order(), _calendar.Sets.Select(x => x.Released));
        Assert.Equal((0, 0, 0, 7, -1, -1), (_calendar.IndexOf("lea"), _calendar.IndexOf("2ed"), _calendar.IndexOf("alpha"), _calendar.IndexOf("hml"), _calendar.IndexOf("10e"), _calendar.IndexOf(null)));
    }

    /// <summary>As the sets were printed, without basic lands; a few of a set's cards the engine can't run (ante, dexterity) may be missing.</summary>
    [Theory]
    [InlineData("lea", 75, 95, 117)]
    [InlineData("arn", 26, 18, 33)]
    [InlineData("atq", 27, 36, 22)]
    [InlineData("leg", 75, 114, 121)]
    [InlineData("drk", 40, 44, 35)]
    [InlineData("fem", 36, 30, 36)]
    [InlineData("ice", 121, 121, 121)]
    [InlineData("hml", 46, 26, 43)]
    [InlineData("all", 55, 43, 46)]
    [InlineData("mir", 110, 110, 110)]
    [InlineData("vis", 62, 55, 50)]
    [InlineData("tmp", 110, 110, 110)]
    [InlineData("exo", 55, 44, 44)]
    [InlineData("inv", 110, 110, 110)]
    [InlineData("lgn", 55, 45, 45)]
    [InlineData("scg", 55, 44, 44)]
    [InlineData("mrd", 110, 88, 88)]
    [InlineData("dst", 55, 55, 55)]
    [InlineData("5dn", 55, 55, 55)]
    public void A_set_has_the_cards_it_had_by_the_rarity_they_had(string code, int common, int uncommon, int rare)
    {
        var set = _calendar.Set(code);
        foreach (var (had, has) in new[] { common, uncommon, rare }.Zip(set.Cards.Select(x => x.Count)))
            Assert.InRange(has, had - 5, had);
        Assert.Equal(set.Count, set.Cards.SelectMany(x => x).Distinct().Count());
        Assert.All(set.Cards.SelectMany(x => x), x => { Assert.False(Starters.IsFree(x)); Assert.True(cards.Market.Of(x) is { Price: > 0 }, x); });
    }

    [Fact]
    public void A_card_is_out_with_the_first_of_its_sets_and_as_rare_as_each_had_it()
    {
        Assert.Equal((0, 2), (_calendar.FirstSet("Lightning Bolt").Index, _calendar.RarityIn("Shivan Dragon", "leb")));
        // In Beta first, which is Alpha's here.
        Assert.Equal(0, _calendar.FirstSet("Volcanic Island").Index);
        Assert.Equal((0, 0), (_calendar.RarityIn("Hymn to Tourach", "fem"), _calendar.RarityIn("Fallen Angel", "lea") ?? 0));
        Assert.Equal((2, 2), (_calendar.RarityIn("Mishra's Factory", "atq"), _calendar.RarityIn("Juzám Djinn", "arn")));
        Assert.Null(_calendar.RarityIn("Juzám Djinn", "lea"));
        Assert.Equal((false, true, true), (_calendar.IsOut("Juzám Djinn", 0), _calendar.IsOut("Juzám Djinn", 1), _calendar.IsOut("Juzám Djinn", 29)));
        Assert.False(_calendar.IsOut("Tarmogoyf", 29));
        Assert.Null(_calendar.FirstSet("A Card of No Set"));
        Assert.Equal(["lea", "ice"], _calendar.SetsOf("Counterspell").Take(2).Select(x => x.Code));
        Assert.Equal(3, _calendar.Out(2).Count);
        Assert.Equal(_calendar.Out(2).SelectMany(x => x.Cards).SelectMany(x => x).Distinct().Order(), _calendar.CardsOut(2).Order());
    }
}
