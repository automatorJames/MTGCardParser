namespace MTGRulesIR.Tests;

/// <summary>Commander-only text lowers to nothing: the game is two-player and not Commander, so the rest of the card plays as printed.</summary>
[Collection(nameof(GrammarCollection))]
public sealed class CommanderTests(GrammarFixture fixture)
{
    [Theory]
    [InlineData("partner (you can have two commanders if both have partner.)")]
    [InlineData("choose a background (you can have a background as a second commander.)")]
    [InlineData("doctor's companion (you can have two commanders if the other is the doctor.)")]
    [InlineData("partner—survivors (you can have two commanders if both have this ability.)")]
    [InlineData("{this} can be your commander.")]
    public void A_commander_only_line_lowers_to_nothing(string text)
    {
        var line = Assert.Single(fixture.Lower(text, "Creature").Lines);

        Assert.True(line.FullyLowered);
        Assert.Empty(line.Abilities);
    }

    // Jeska's Will: no one controls a commander here, so it's "choose one" and its modes.
    [Fact]
    public void A_spell_extra_for_controlling_a_commander_leaves_the_rest_of_the_spell()
    {
        var rules = fixture.Lower("choose one. if you control a commander as you cast this spell, you may choose both instead.\n• add {r} for each card in target opponent's hand.\n• exile the top three cards of your library. you may play them this turn.", "Sorcery");

        Assert.All(rules.Lines, x => Assert.True(x.FullyLowered));
        // "Choose one" is the first line's only ability; the modes follow as lines of their own.
        Assert.IsType<SpellAbility>(Assert.Single(rules.Lines[0].Abilities));
    }
}
