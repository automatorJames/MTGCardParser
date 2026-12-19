namespace MTGRulesIR.Tests;

/// <summary>"Activate only during your turn, before attackers are declared": two timings that must both hold.</summary>
[Collection(nameof(GrammarCollection))]
public sealed class TurnWindowTests(GrammarFixture fixture)
{
    [Fact]
    public void During_your_turn_before_attackers_is_two_timings()
    {
        var line = Assert.Single(fixture.Lower("{t}: you gain 1 life. activate only during your turn, before attackers are declared.", "Creature").Lines);

        Assert.True(line.FullyLowered, string.Join("; ", line.Opaque));
        var limits = Assert.IsType<ActivationLimits>(line.Abilities[1]);
        Assert.Collection(limits.Timings,
            x => { Assert.Equal("During", x.Kind); Assert.Equal("Turn", x.Phase.Phase); },
            x => { Assert.Equal("Before", x.Kind); Assert.Equal("DeclareAttackers", x.Phase.Phase); });
    }
}
