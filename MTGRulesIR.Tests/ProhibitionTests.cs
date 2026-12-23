namespace MTGRulesIR.Tests;

/// <summary>What can't happen, tokens of a color, and cards chosen by lot (Rules.Prohibitions).</summary>
[Collection(nameof(GrammarCollection))]
public sealed class ProhibitionTests(GrammarFixture fixture)
{
    T One<T>(string text, string types = "Creature") where T : class => Assert.Single(NodeWalker.Nodes(fixture.LowerAbility(text, types)).OfType<T>());

    [Theory]
    [InlineData("create a 2/2 elemental creature token that's all colors.", 5)]
    [InlineData("create two 1/1 warrior creature tokens that are red, green, and white.", 3)]
    public void Token_colors(string text, int colors) => Assert.Equal(colors, One<TokenSpec>(text).Colors.Count);

    [Fact]
    public void Standing_rules_are_static()
    {
        Assert.IsType<StaticAbility>(fixture.LowerAbility("non-human werewolves you control can't transform.", "Creature"));
        Assert.IsType<StaticAbility>(fixture.LowerAbility("permanents can't phase in.", "Creature"));
        Assert.IsType<StaticAbility>(fixture.LowerAbility("creatures you control can't have -1/-1 counters put on them.", "Creature"));
    }

    [Fact]
    public void Cards_in_hand_are_still_a_hand_size() => One<HandSize>("as long as you have seven or more cards in hand, this creature gets +2/+1.");

    [Fact]
    public void Untapping_no_more_than_a_number() => Assert.Equal(new Fixed(2), One<UntapLimit>("players can't untap more than two permanents during their untap steps.").Max);

    [Fact]
    public void Two_colors_of_blockers() => Assert.Equal(2, One<QualifierChoice>("this creature can't be blocked by black and/or red creatures.").Options.Count);
}
