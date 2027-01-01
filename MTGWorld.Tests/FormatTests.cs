using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using MTGDuel.Server.Decks;
using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

/// <summary>The rules of the shops' tournaments are those of the time: what was allowed, restricted and banned as each set came out.</summary>
[Collection(WithCards.Name)]
public class FormatTests(Cards cards)
{
    readonly Formats _formats = cards.Services.GetRequiredService<Formats>();
    int At(string set) => cards.Calendar.Sets.Single(x => x.Key == set).Index;

    /// <summary>"4" as many as usual, "1" one, "ban", "out" or "early".</summary>
    string How(string card, string set) => _formats.Of(card, At(set)) switch
    {
        { Most: 0, Why: "banned" } => "ban",
        { Most: 0, Why: var why } => why,
        { Most: { } most } => $"{most}",
        _ => "any",
    };

    [Theory]
    [InlineData("Mox Pearl", "alpha 1; fallen 1; iceage out; scourge out")]
    [InlineData("Black Lotus", "alpha 1; dark 1; homelands out")]
    [InlineData("Icy Manipulator", "alpha 1; arabian 1; antiquities 4; fallen 4")]
    [InlineData("Channel", "alpha 4; antiquities 1; fallen 1; iceage 1; homelands ban; alliances ban; visions ban; weatherlight out")]
    [InlineData("Mind Twist", "alpha 4; legends 4; dark 1; iceage 1; homelands 1; alliances ban; visions ban; weatherlight out")]
    [InlineData("Black Vise", "alpha 4; homelands 4; alliances 1; mirage 1; visions ban; weatherlight out")]
    [InlineData("Balance", "alpha 4; fallen 4; iceage 1; mirage 1; visions ban; weatherlight out")]
    [InlineData("Lightning Bolt", "alpha 4; visions 4; weatherlight out")]
    [InlineData("Juggernaut", "alpha 4; fallen 4; iceage out; weatherlight out")]
    [InlineData("Serra Angel", "alpha 4; visions 4; weatherlight out; prophecy out; planeshift out; apocalypse 4; scourge 4")]
    [InlineData("Necropotence", "fallen early; iceage 4; mirage 4; visions out; weatherlight 4; legacy 4; destiny out; scourge out")]
    [InlineData("Strip Mine", "legends 4; iceage 4; alliances 4; mirage 1; visions ban; weatherlight out")]
    [InlineData("Hymn to Tourach", "fallen 4; alliances 4; mirage 1; visions out")]
    [InlineData("Zuran Orb", "iceage 4; homelands 1; mirage 1; visions out; weatherlight ban; tempest out")]
    [InlineData("Swords to Plowshares", "alpha 4; iceage 4; visions 4; weatherlight 4; tempest out")]
    [InlineData("Erhnam Djinn", "arabian 4; iceage out; homelands 4; visions 4; weatherlight out; judgment 4; scourge 4")]
    [InlineData("Tolarian Academy", "saga 4; legacy ban; prophecy ban; invasion out")]
    [InlineData("Memory Jar", "legacy ban; masques ban; invasion out")]
    [InlineData("Lotus Petal", "tempest 4; legacy 4; destiny ban; masques out")]
    [InlineData("Cursed Scroll", "tempest 4; destiny 4; masques out")]
    [InlineData("Wasteland", "tempest 4; destiny 4; masques out")]
    [InlineData("Dark Ritual", "alpha 4; destiny 4; apocalypse 4; odyssey out")]
    [InlineData("Rishadan Port", "prophecy 4; masques 4; apocalypse 4; odyssey out")]
    [InlineData("Fact or Fiction", "prophecy early; invasion 4; judgment 4; onslaught out")]
    [InlineData("Psychatog", "odyssey 4; scourge 4")]
    [InlineData("Birds of Paradise", "alpha 4; visions 4; weatherlight 4; scourge 4")]
    [InlineData("Shivan Dragon", "alpha 4; tempest 4; prophecy out; scourge 4")]
    public void A_card_may_be_played_as_it_could_then(string card, string when)
    {
        foreach (var x in when.Split("; ").Select(x => x.Split(' ')))
            Assert.True(How(card, x[0]) == x[1], $"{card} in {x[0]} is {How(card, x[0])} and should be {x[1]}");
    }

    [Fact]
    public void Basic_lands_are_always_allowed_and_of_each_legend_there_was_only_one()
    {
        for (var n = 0; n < Formats.Periods.Count; n++)
            Assert.All(Starters.Basics, x => Assert.Null(_formats.Of(x, n).Most));
        Assert.Equal(["4", "1", "1", "4"], new[] { "legends", "dark", "fallen", "homelands" }.Select(x => How("Nicol Bolas", x)));
        Assert.Equal("1", How("Skeleton Ship", "iceage"));
        Assert.Equal("4", How("Skeleton Ship", "homelands"));
    }

    /// <summary>Whatever is named in the rules is a card, each set has its own line, and something can be played at any time.</summary>
    [Fact]
    public void The_rules_are_whole()
    {
        Assert.Equal(cards.Calendar.Sets.Select(x => x.Key), Formats.Periods.Select(x => x.Set));
        Assert.Equal(Formats.Periods.OrderBy(x => x.AsOf), Formats.Periods);
        for (var n = 0; n < Formats.Periods.Count; n++)
        {
            var (period, view) = (Formats.At(n), _formats.View(n));
            // (Most of all in Modern, which a few of the last sets are played in.)
            Assert.InRange(view.Legal.Count, 250, 20000);
            Assert.InRange(period.Word.Length, 30, 150);
            Assert.All(view.Sets, x => Assert.NotEmpty(x.Name));
            Assert.Contains(view.Sets, x => x.Key == period.Set);
            Assert.All(view.Restricted, x => Assert.Contains(x, view.Legal));
            Assert.All(view.Banned, x => Assert.DoesNotContain(x, view.Legal));
        }
    }

    [Fact]
    public void What_a_new_set_changes_is_told()
    {
        var saga = _formats.Change(At("saga"));
        Assert.Equal(["mirage", "visions", "weatherlight"], saga.Left.Select(x => x.Key));
        Assert.Contains("River Boa", saga.Gone);
        Assert.Empty(saga.Banned);
        var legacy = _formats.Change(At("legacy"));
        Assert.Empty(legacy.Left);
        // Memory Jar was banned as it came out.
        Assert.Contains("Tolarian Academy", legacy.Banned);
        Assert.Contains("Erhnam Djinn", _formats.Change(At("homelands")).Back);
        Assert.Contains("Fourth Edition", _formats.Change(At("weatherlight")).Left.Select(x => x.Name));
        Assert.Null(_formats.Change(0));
        // Several sets at once, as when one skips ahead: all that changed on the way.
        var both = _formats.Change(At("legacy"), At("exodus"));
        Assert.Superset(saga.Left.Select(x => x.Code).ToHashSet(), both.Left.Select(x => x.Code).ToHashSet());
        Assert.Superset(legacy.Banned.ToHashSet(), both.Banned.ToHashSet());
        // A deck of Tempest is good until Tempest leaves, one with a core card that is dropped only until then, and one of the last sets for good.
        Assert.Equal("masques", _formats.Until(["Mogg Fanatic", "Mountain"], At("tempest")).Key);
        Assert.Equal("weatherlight", _formats.Until(["Lightning Bolt"], At("iceage")).Key);
        Assert.Null(_formats.Until([cards.Services.GetRequiredService<Calendar>().Sets[^1].Cards[0][0]], cards.Calendar.Sets.Count - 1));
    }

    sealed record Case(string Say, int Released, DeckEntry[] Main, DeckEntry[] Side, string[] Troubles, Dictionary<string, string> Cards);

    /// <summary>The page marks an open deck by itself (tests/legality.test.ts), from the same cases.</summary>
    [Fact]
    public void A_deck_is_judged_as_the_page_judges_it()
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "MTGCardParser.sln")))
            root = Path.GetDirectoryName(root);
        foreach (var x in JsonSerializer.Deserialize<Case[]>(File.ReadAllText(Path.Combine(root, "MTGWorld.Tests", "legality.json")), JsonSerializerOptions.Web))
        {
            var check = _formats.Check(x.Main, x.Side, x.Released);
            Assert.True(x.Troubles.SequenceEqual(check.Troubles), $"{x.Say}: {string.Join("; ", check.Troubles)}");
            Assert.Equal(x.Cards.OrderBy(c => c.Key), check.Cards.OrderBy(c => c.Key));
            Assert.Equal(x.Troubles.Length == 0, check.Legal);
        }
    }
}
