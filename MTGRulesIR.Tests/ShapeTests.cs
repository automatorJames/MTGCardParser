namespace MTGRulesIR.Tests;

/// <summary>What a permanent is or becomes (Rules.Shapes).</summary>
[Collection(nameof(GrammarCollection))]
public sealed class ShapeTests(GrammarFixture fixture)
{
    T One<T>(string text, string types = "Creature") where T : class => Assert.Single(NodeWalker.Nodes(fixture.LowerAbility(text, types)).OfType<T>());

    [Fact]
    public void A_keyword_with_a_cost_keeps_it()
    {
        var animate = One<Animate>("until end of turn, this land becomes a 7/7 blue giant creature with ward {3}.", "Land");
        Assert.NotNull(Assert.Single(animate.Keywords).Cost);
    }

    [Fact]
    public void What_it_still_is_and_is_no_longer()
    {
        Assert.Equal("Land", One<Animate>("enchanted land is a 5/6 green treefolk creature that's still a land.", "Enchantment").Still);
        Assert.True(One<BecomesAspect>("until end of turn, this permanent becomes a 4/4 spirit artifact creature that's no longer an equipment.", "Artifact").Negated);
    }

    [Fact]
    public void Your_choice_of_creatures() =>
        Assert.Equal(3, One<ChoiceOf>("as this creature enters, it becomes your choice of a 3/3 creature, a 2/2 creature with flying, or a 1/6 creature with defender.").Options.Count);

    [Theory]
    [InlineData("you may have your life total become the number of cards in your hand.")]
    [InlineData("your life total becomes half your starting life total, rounded up.")]
    [InlineData("target player's life total becomes 1.")]
    public void Life_totals(string text) => One<SetLifeTotal>(text, "Sorcery");

    /// <summary>"And scry 1" after a token is a thing done, and no ability of the token.</summary>
    [Fact]
    public void And_after_a_token_is_no_ability() =>
        Assert.Null(One<TokenSpec>("create a 1/1 white rabbit creature token and scry 1.", "Sorcery").Keywords);
}
