namespace MTGRulesIR.Tests;

/// <summary>What spells and abilities cost, and which spells may be cast for nothing.</summary>
[Collection(nameof(GrammarCollection))]
public sealed class CostWordingTests(GrammarFixture fixture)
{
    T One<T>(string text, string types = "Creature") where T : class => Assert.Single(NodeWalker.Nodes(fixture.LowerAbility(text, types)).OfType<T>());

    ObjectFilter Costed(string text) => Assert.IsType<ObjectSelector>(One<CostModification>(text).Spells).Filter;

    [Fact]
    public void Each_spell_is_all_of_them() =>
        Assert.Equal(["Red", "Green"], Assert.Single(Costed("each spell you cast that's red or green costs {1} less to cast.").With.OfType<QualifierChoice>()).Options.Select(x => x.Quality));

    [Fact]
    public void Who_does_not_own_them() =>
        Assert.True(Assert.Single(Costed("spells you cast but don't own cost {1} less to cast.").With.OfType<OwnedByController>()).Negated);

    [Theory]
    [InlineData("the first creature spell with flying you cast during each of your turns costs {1} less to cast.", true)]
    [InlineData("the first creature spell with flying you cast each turn costs {1} less to cast.", false)]
    public void The_first_in_your_turns(string text, bool yours)
    {
        var filter = Costed(text);
        Assert.Contains(filter.Qualifiers, x => x.Quality == "EachTurn");
        Assert.Equal(yours, filter.With.OfType<CastDuring>().Any());
        Assert.Contains(filter.With, x => x is HasKeywords);
    }

    [Theory]
    [InlineData("enchanted artifact's activated abilities cost {2} less to activate.")]
    [InlineData("activated abilities of creature cards in your graveyard cost {1} less to activate.")]
    [InlineData("equip abilities you activate of other equipment cost {1} less to activate.")]
    public void Abilities_of_something(string text) =>
        Assert.Equal(Relation.AbilityOf, Assert.Single(Costed(text).With.OfType<Related>()).Relation);

    [Theory]
    [InlineData("noncreature spells your opponents cast cost {2} more to cast until your next turn.")]
    [InlineData("spells with the chosen name cost {1} less to cast this turn.")]
    public void For_a_time(string text) => Assert.IsType<CostModification>(One<Lasting>(text, "Sorcery").Effect);

    /// <summary>A spell to be cast from somewhere other than one's own zones is a card there that is no land.</summary>
    [Theory]
    [InlineData("you may cast an instant or sorcery spell from that player's graveyard without paying its mana cost.", "Graveyard")]
    [InlineData("you may cast a spell from among cards in exile with page counters on them without paying its mana cost.", "Exile")]
    [InlineData("you may cast an instant or sorcery spell with mana value 3 or less from a graveyard without paying its mana cost.", "Graveyard")]
    public void Cast_from_elsewhere(string text, string zone)
    {
        var play = One<PlayCard>(text, "Sorcery");
        var filter = Assert.IsType<ObjectSelector>(play.Card).Filter;
        Assert.True(play.Free);
        Assert.Equal(zone, filter.Zone.Zone);
        Assert.Contains(filter.Qualifiers, x => x is { Quality: "Land", Negated: true });
    }

    [Fact]
    public void As_big_as_the_greatest() =>
        Assert.Equal("Power", One<Extreme>("you may cast a spell from your hand with mana value less than or equal to the greatest power among attacking creatures you control without paying its mana cost.").Characteristic);
}
