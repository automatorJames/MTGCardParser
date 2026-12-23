namespace MTGRulesIR.Tests;

/// <summary>What copies are copies of and how they differ from it (Rules.Copies).</summary>
[Collection(nameof(GrammarCollection))]
public sealed class CopyTests(GrammarFixture fixture)
{
    T One<T>(string text, string types = "Creature") where T : class => Assert.Single(NodeWalker.Nodes(fixture.LowerAbility(text, types)).OfType<T>());

    /// <summary>Everything said after "except" belongs to the copy, however many changes there are and however they are joined.</summary>
    [Theory]
    [InlineData("create a token that's a copy of target creature, except it's not legendary and it's a 4/4 hero in addition to its other types.", 2)]
    [InlineData("create a token that's a copy of target creature, except it's 1/1, it's a spirit in addition to its other types, and it has flying.", 3)]
    [InlineData("create a token that's a copy of target creature, except it's 1/1, and it's a spirit in addition to its other types.", 2)]
    [InlineData("create a token that's a copy of target creature, except it's a wall in addition to its other types and has defender.", 2)]
    [InlineData("create a token that's a copy of target creature, except it's a wall in addition to its other types and it has \"{t}: draw a card.\"", 2)]
    [InlineData("create two tokens that are copies of the sacrificed creature, except they're not legendary.", 1)]
    public void Tokens(string text, int changes) => Assert.Equal(changes, One<TokenCopy>(text, "Sorcery").Exceptions.Count);

    [Theory]
    [InlineData("this creature becomes a copy of target creature until end of turn, except his name is {this}, he's 4/4, and he has flying and this ability.", 4)]
    [InlineData("you may have this creature enter as a copy of any creature on the battlefield, except it's a bird in addition to its other types and it has flying.", 2)]
    public void What_becomes_one(string text, int changes) => Assert.Equal(changes, One<BecomeCopy>(text).Exceptions.Count);

    [Fact]
    public void A_copy_for_a_time_holds_the_time() =>
        Assert.NotNull(One<BecomeCopy>("until your next turn, target legendary creature you control becomes a copy of target creature card in exile.", "Artifact").Duration);

    /// <summary>"It's a 3/3 ninja creature" without a copy is no change to one.</summary>
    [Fact]
    public void Without_a_copy_it_is_this() =>
        Assert.IsType<Self>(One<Animate>("as long as this creature has a flying counter on it, it's a 3/4 ninja creature.").Objects);

    [Theory]
    [InlineData("copy that spell, except the copy isn't legendary.")]
    [InlineData("copy target creature spell you control, except it isn't legendary if the spell is legendary.")]
    [InlineData("copy target instant or sorcery spell, except that the copy is red.")]
    public void The_change_is_to_the_copy_of_a_spell(string text) =>
        Assert.Equal("Copy", Assert.Single(Assert.IsType<ObjectSelector>(One<BecomesAspect>(text, "Instant").Objects).Filter.Kinds).Value);

    [Fact]
    public void All_but_some() =>
        Assert.Single(NodeWalker.Nodes(fixture.LowerAbility("{this} deals 2 damage to each creature except for creatures you control with flying.", "Sorcery")).OfType<Related>(), x => x.Relation == Relation.OtherThan);
}
