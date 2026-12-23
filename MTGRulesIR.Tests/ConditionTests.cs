namespace MTGRulesIR.Tests;

/// <summary>Conditions on what was attacked with, put somewhere or isn't (Rules.Conditions), what "it" is beside a card named in passing, and a card called by its short name (OwnName).</summary>
[Collection(nameof(GrammarCollection))]
public sealed class ConditionTests(GrammarFixture fixture)
{
    Conditional Conditional(string text, string types = "Sorcery") =>
        fixture.Lower(text, types).Lines[0].Abilities.SelectMany(NodeWalker.Nodes).OfType<Conditional>().First();

    [Fact]
    public void It_is_not_a_kind()
    {
        var condition = Assert.IsType<IsKind>(Conditional("choose target creature. if it's not a vehicle, tap it.").If);
        Assert.Equal((true, "Vehicle"), (condition.Negated, Assert.Single(condition.Kinds).Value));
    }

    [Theory]
    [InlineData("exile target creature. if it had mana value 3 or less, draw a card.", Comparison.LessOrEqual)]
    [InlineData("exile target creature. if that creature had mana value 3 or greater, draw a card.", Comparison.GreaterOrEqual)]
    public void It_had_a_mana_value_within_a_bound(string text, Comparison comparison) =>
        Assert.Equal(comparison, Assert.IsType<CompareCount>(Conditional(text).If).Comparison);

    [Fact]
    public void X_is_a_number_or_greater()
    {
        var condition = Assert.IsType<CompareCount>(Conditional("draw x cards. if x is 4 or greater, you gain 2 life.").If);
        Assert.Equal((new Variable("X"), Comparison.GreaterOrEqual, new Fixed(4)), (condition.Count, condition.Comparison, condition.Threshold));
    }

    [Fact]
    public void What_you_put_somewhere_this_way()
    {
        var condition = Assert.IsType<WasAffectedThisWay>(Conditional("you may put a land card from your hand onto the battlefield. if you put a cave onto the battlefield this way, you gain 4 life.").If);
        Assert.Equal("Enters", condition.Action);
    }

    /// <summary>"It" is the creature, not the card the creature is told apart from; where only the card can be meant, it is.</summary>
    [Theory]
    [InlineData("whenever a creature other than this creature dies, you gain life equal to its power.", false)]
    [InlineData("creatures with power less than this creature's power can't block it.", true)]
    public void It_beside_a_card_named_in_passing(string text, bool self)
    {
        var nodes = NodeWalker.Nodes(fixture.LowerAbility(text)).ToList();
        Assert.Equal(self, nodes.Any(x => x is CharacteristicOf { Characteristic: "Power", Of: Self } or CombatRestriction { By: Self }));
    }

    [Theory]
    [InlineData("Haakon, Stromgald Scourge", "as long as haakon is on the battlefield, draw.", "as long as {this} is on the battlefield, draw.")]
    [InlineData("Hazduhr the Abbot", "hazduhr's power", "{this}'s power")]
    [InlineData("The Balrog, Durin's Bane", "the balrog can't be blocked.", "{this} can't be blocked.")]
    [InlineData("Rhino, Terrible Trampler", "another rhino you control", null)]
    [InlineData("Boo, Loyal Hamster", "create a token named boo", null)]
    [InlineData("Growing Rites of Itlimoc // Itlimoc, Cradle of the Sun", "transform growing rites of itlimoc.", "transform {this}.")]
    public void A_card_by_its_short_name(string card, string text, string read) =>
        Assert.Equal(read, OwnName.AsThis(card, "Legendary", text));

    /// <summary>Only a legend's name is cut short where it has no comma.</summary>
    [Fact]
    public void Other_names_are_whole() =>
        Assert.Null(OwnName.AsThis("Rage of Ancients", null, "rage counters"));
}
