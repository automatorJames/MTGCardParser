namespace MTGRulesIR.Tests;

/// <summary>What objects become, are still or are no longer, phases added to a turn, and what mana gives the spell it is spent on (Rules.Becoming).</summary>
[Collection(nameof(GrammarCollection))]
public sealed class BecomingTests(GrammarFixture fixture)
{
    [Theory]
    [InlineData("{1}: this creature's base power and toughness become 4/2 until end of turn.", true, true)]
    [InlineData("{1}: this creature's base power becomes equal to target creature's power.", true, false)]
    [InlineData("{1}: the base power and toughness of target human you control become equal to this creature's power and toughness until end of turn.", true, true)]
    public void Base_stats_become(string text, bool power, bool toughness)
    {
        var stats = Assert.IsType<Pump>(Assert.IsType<ActivatedAbility>(fixture.LowerAbility(text)).Effect).BaseStats;
        Assert.Equal((power, toughness), (stats.Power is not null, stats.Toughness is not null));
    }

    [Fact]
    public void Creatures_that_are_still_lands()
    {
        var animate = Assert.IsType<Animate>(Assert.IsType<StaticAbility>(fixture.LowerAbility("all swamps are 1/1 black creatures that are still lands.", "Artifact")).Effect);
        Assert.Equal(("Land", "Creature", "Black"), (animate.Still, Assert.Single(animate.Types), Assert.Single(animate.Colors)));
    }

    [Fact]
    public void Lands_no_longer_snow()
    {
        var becomes = Assert.IsType<BecomesAspect>(Assert.IsType<StaticAbility>(fixture.LowerAbility("all lands are no longer snow.", "Enchantment")).Effect);
        Assert.Equal((true, "Snow"), (becomes.Negated, Assert.Single(becomes.Aspects).Value));
    }

    /// <summary>The condition right after the trigger holds for all the ability does, the added combat phase included.</summary>
    [Fact]
    public void First_combat_phase_of_the_turn()
    {
        var trigger = Assert.IsType<TriggeredAbility>(fixture.LowerAbility("whenever this creature attacks, if it's the first combat phase of the turn, untap it. after this phase, there is an additional combat phase."));
        Assert.True(Assert.IsType<ItsPhase>(trigger.If).First);
    }

    [Fact]
    public void Draws_that_many_cards_plus_one()
    {
        var steps = Assert.IsType<Sequence>(Assert.IsType<TriggeredAbility>(fixture.LowerAbility("when this creature dies, discard any number of cards, then draw that many cards plus one.")).Effect).Steps;
        Assert.Equal(new Adjusted(new Special("ThatMany"), Adjustment: new Fixed(1)), Assert.IsType<Draw>(steps[1]).Count);
    }
}
