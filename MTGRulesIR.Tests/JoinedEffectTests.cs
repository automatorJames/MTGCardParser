namespace MTGRulesIR.Tests;

/// <summary>Two effects in one sentence, joined by ", and" or "and".</summary>
[Collection(nameof(GrammarCollection))]
public sealed class JoinedEffectTests(GrammarFixture fixture)
{
    T Effect<T>(string text) where T : Effect =>
        Assert.IsType<T>(NodeWalker.Nodes(fixture.LowerAbility(text, "Sorcery")).OfType<Effect>().First());

    [Theory]
    [InlineData("tap target creature, and you gain 2 life.")]
    [InlineData("tap target creature and you gain 2 life.")]
    public void One_and_the_other(string text) =>
        Assert.Collection(Effect<Sequence>(text).Steps, x => Assert.IsType<Tap>(x), x => Assert.IsType<GainLife>(x));

    /// <summary>What an "if" or an "otherwise" is said of is both halves.</summary>
    [Fact]
    public void Both_halves_under_the_if() =>
        Assert.Equal(2, Assert.IsType<Sequence>(Effect<Conditional>("if a goblin is sacrificed this way, create a treasure token, and you gain 2 life.").Then).Steps.Count);

    [Fact]
    public void Both_halves_under_the_otherwise() =>
        Assert.Equal(2, Assert.IsType<Sequence>(Effect<Otherwise>("otherwise, you gain 2 life and this creature deals 2 damage to each opponent.").Effect).Steps.Count);

    /// <summary>"You may draw a card and proliferate": both or neither.</summary>
    [Fact]
    public void Both_halves_under_the_may() =>
        Assert.Equal(2, Assert.IsType<Sequence>(Effect<Optional>("you may draw a card and proliferate.").Effect).Steps.Count);

    /// <summary>The last keyword of "gains flying and vigilance" is gained like the first.</summary>
    [Fact]
    public void A_second_keyword_is_no_second_effect()
    {
        var ability = fixture.LowerAbility("until end of turn, target creature becomes a hero with base power and toughness 3/4 and gains flying and vigilance.", "Sorcery");
        Assert.Equal(["Flying", "Vigilance"], Assert.Single(NodeWalker.Nodes(ability).OfType<Pump>()).Keywords.Select(x => x.Keyword));
        Assert.DoesNotContain(NodeWalker.Nodes(ability), x => x is KeywordAction);
    }

    /// <summary>An "and" that belongs to something else is left to it.</summary>
    [Fact]
    public void Instead_keeps_both_halves() =>
        Assert.Equal(2, NodeWalker.Nodes(fixture.LowerAbility("if you would draw a card, instead you draw two cards and you lose 1 life.", "Creature")).OfType<Instead>().Single().Effect is Sequence { Steps.Count: var steps } ? steps : 0);
}
