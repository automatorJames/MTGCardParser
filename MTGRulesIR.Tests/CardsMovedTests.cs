namespace MTGRulesIR.Tests;

/// <summary>What is done with cards: which are moved, from where, and what is paid for them (Rules.CardsMoved, ThisWay).</summary>
[Collection(nameof(GrammarCollection))]
public sealed class CardsMovedTests(GrammarFixture fixture)
{
    T One<T>(string text, string types = "Creature") where T : class => Assert.Single(NodeWalker.Nodes(fixture.LowerAbility(text, types)).OfType<T>());

    /// <summary>Those of the players who fit do it, and not everyone, where the effect has no place for its player.</summary>
    [Fact]
    public void Each_opponent_who_keeps_its_condition() =>
        Assert.Contains(NodeWalker.Nodes(One<PlayerDoes>("each opponent who has three or more poison counters exiles the top card of their library.").Player), x => x is HasCountersCondition);

    /// <summary>In a spell it's what the step before acted on; in a trigger what the trigger is about.</summary>
    [Fact]
    public void Equal_or_lesser_than_what_was_named()
    {
        Assert.Equal(Comparison.LessOrEqual, One<CharacteristicCompared>("you may cast a spell with equal or lesser mana value from your hand without paying its mana cost.", "Instant").Comparison);
        Assert.Equal(Comparison.LessOrEqual, One<RelativeCharacteristic>("when this creature dies, return another target creature card with equal or lesser power from your graveyard to the battlefield.").Comparison);
    }

    [Theory]
    [InlineData("{2}: put this card from your graveyard on top of your library.")]
    [InlineData("{4}: put this card from your hand onto the battlefield.")]
    public void This_card_is_itself_wherever_it_is(string text) => Assert.IsType<Self>(One<ChangeZone>(text).Objects);

    [Fact]
    public void One_card_in_each_place()
    {
        var moves = NodeWalker.Nodes(fixture.LowerAbility("put one of those cards into your hand, one into your graveyard, and one on the bottom of your library.", "Sorcery")).OfType<ChangeZone>().ToList();
        Assert.Equal(["Hand", "Graveyard", "Library"], moves.Select(x => x.To.Zone));
        Assert.All(moves, x => Assert.IsType<Fixed>(((ObjectSelector)x.Objects).Count));
    }
}
