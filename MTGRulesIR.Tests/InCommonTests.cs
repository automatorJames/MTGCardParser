namespace MTGRulesIR.Tests;

/// <summary>What things have in common with one another, and with something just named.</summary>
[Collection(nameof(GrammarCollection))]
public sealed class InCommonTests(GrammarFixture fixture)
{
    T One<T>(string text, string types = "Creature") where T : class => Assert.Single(NodeWalker.Nodes(fixture.LowerAbility(text, types)).OfType<T>());

    [Theory]
    [InlineData("destroy target creature with the same name as this creature.", "Name", false)]
    [InlineData("destroy each creature with the same mana value as the sacrificed creature.", "ManaValue", false)]
    [InlineData("counter target spell if it shares a color with a creature you control.", "Color", false)]
    [InlineData("whenever you cast an instant or sorcery spell that has the same name as a card in your graveyard, draw a card.", "Name", false)]
    [InlineData("whenever a player casts a spell that shares a color or mana value with the exiled card, draw a card.", "ColorOrManaValue", false)]
    [InlineData("whenever a player casts a spell that doesn't share a creature type with a creature you control, draw a card.", "CreatureType", true)]
    [InlineData("{this} has all activated abilities of creatures you control that don't have the same name as this creature.", "Name", true)]
    public void With_something_named(string text, string characteristic, bool negated)
    {
        var shares = One<SharesCharacteristic>(text, text.StartsWith("counter") ? "Instant" : "Creature");
        Assert.Equal((characteristic, negated), (shares.Characteristic, shares.Negated));
    }

    [Theory]
    [InlineData("return two target creature cards that share a creature type from your graveyard to your hand.", "CreatureType")]
    [InlineData("reveal two cards from your hand that share a color: draw a card.", "Color")]
    [InlineData("discard two nonland cards with the same name: draw four cards.", "Name")]
    [InlineData("tap two untapped creatures you control that share a creature type: draw a card.", "CreatureType")]
    [InlineData("choose two target creatures that share no creature types.", "DifferentCreatureTypes")]
    public void With_one_another(string text, string aspect) => Assert.Equal(aspect, One<ShareAspect>(text).Aspect);

    /// <summary>The most of them that have it in common, not whether there are that many.</summary>
    [Theory]
    [InlineData("if you control at least two creatures that share a creature type, draw a card.", "CreatureType")]
    [InlineData("this creature can't be blocked unless defending player controls three or more creatures that share a creature type.", "CreatureType")]
    [InlineData("if you control eight or more artifacts with the same name as one another, you win the game.", "Name")]
    public void So_many_that_share(string text, string aspect) => Assert.Equal(aspect, One<MostInCommon>(text).Aspect);

    /// <summary>"The exiled card" in a standing rule is the one another of its abilities exiled; after an exile on the line, that one.</summary>
    [Fact]
    public void The_exiled_card() =>
        Assert.Equal(Relation.ExiledWith, One<Related>("spells you cast that share a card type with the exiled card cost {2} less to cast.", "Artifact").Relation);

    /// <summary>A trigger comes before what it delays: "when …, return this card … at the beginning of the next end step".</summary>
    [Fact]
    public void A_trigger_is_not_delayed_itself() =>
        Assert.IsType<TriggeredAbility>(Assert.Single(fixture.LowerAbility("when a spell or ability an opponent controls causes you to discard this card, return this card from your graveyard to your hand at the beginning of the next end step.", "Instant") is Ability only ? new[] { only } : []));
}
