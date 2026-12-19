namespace MTGRulesIR.Tests;

/// <summary>Activation and cast timings with more than one part: "during your turn, before attackers are declared" and "during the declare attackers step and only if you've been attacked this step" must both hold; "only if this land entered this turn or if you control a basic land" needs either.</summary>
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

    [Fact]
    public void A_portal_fog_needs_the_declare_attackers_step_and_an_attacking_opponents_creature()
    {
        var line = Assert.Single(fixture.Lower("cast this spell only during the declare attackers step and only if you've been attacked this step.", "Instant").Lines);

        var limits = Assert.IsType<ActivationLimits>(Assert.Single(line.Abilities));
        Assert.True(limits.ForCasting);
        Assert.Collection(limits.Timings,
            x => { Assert.Equal("During", x.Kind); Assert.Equal("DeclareAttackersStep", x.Phase.Phase); },
            x => { Assert.Equal("If", x.Kind); Assert.IsType<Controls>(x.If); });
    }

    [Fact]
    public void Combat_on_an_opponents_turn_is_their_combat()
    {
        var line = Assert.Single(fixture.Lower("cast this spell only during combat on an opponent's turn.", "Instant").Lines);

        var timing = Assert.Single(Assert.IsType<ActivationLimits>(Assert.Single(line.Abilities)).Timings);
        Assert.Equal(PlayerKind.AnyOpponent, Assert.IsType<PlayerSelector>(timing.Phase.Whose).Kind);
    }

    [Fact]
    public void Conditions_joined_by_or_need_either()
    {
        var line = Assert.Single(fixture.Lower("{t}: add {w} or {u}. activate only if this land entered this turn or if you control a basic land.", "Land").Lines);

        var timing = Assert.Single(Assert.IsType<ActivationLimits>(line.Abilities[1]).Timings);
        Assert.Equal(2, Assert.IsType<Or>(timing.If).Conditions.Count);
    }
}
