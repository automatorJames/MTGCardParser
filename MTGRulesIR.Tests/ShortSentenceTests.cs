namespace MTGRulesIR.Tests;

/// <summary>Short sentences beside an effect (Rules.ShortSentences) and what a granted keyword costs (KeywordCosts).</summary>
[Collection(nameof(GrammarCollection))]
public sealed class ShortSentenceTests(GrammarFixture fixture)
{
    [Fact]
    public void Excess_damage_goes_to_the_controller()
    {
        var excess = Assert.Single(Assert.IsType<DealDamage>(Assert.IsType<SpellAbility>(fixture.LowerAbility("excess damage is dealt to that creature's controller instead.", "Sorcery")).Effect).Portions);
        Assert.Equal("ExcessDamage", Assert.IsType<AmountThisWay>(excess.Amount).Kind);
        Assert.Equal(PlayerKind.ControllerOf, Assert.IsType<PlayerSelector>(excess.To).Kind);
    }

    /// <summary>"Six {g}" is six of the symbol.</summary>
    [Fact]
    public void Mana_by_the_number() =>
        Assert.Equal(6, Assert.IsType<ManaAmount>(Assert.Single(Assert.IsType<AddMana>(Assert.IsType<ActivatedAbility>(fixture.LowerAbility("{t}: add six {g}.", "Land")).Effect).Options)).Symbols.Count);

    [Theory]
    [InlineData("target creature that crewed it this turn gains flying until end of turn.", "CrewsAVehicle")]
    [InlineData("target creature that saddled it this turn gains flying until end of turn.", "SaddlesAMount")]
    public void Who_crewed_it(string text, string named) =>
        Assert.Contains(NodeWalker.Nodes(fixture.LowerAbility(text, "Sorcery")), x => x is ObjectEvent happened && happened.Events.Contains(named));

    /// <summary>"All permanents except for artifacts and lands": neither.</summary>
    [Fact]
    public void All_except_for()
    {
        var filter = Assert.IsType<ObjectSelector>(Assert.IsType<Destroy>(Assert.IsType<SpellAbility>(fixture.LowerAbility("destroy all permanents except for artifacts and lands.", "Sorcery")).Effect).Objects).Filter;
        Assert.Equal(["Artifact", "Land"], filter.Qualifiers.Where(x => x.Negated).Select(x => x.Quality));
    }

    [Fact]
    public void Cumulative_upkeep_paid_by_doing_something() =>
        Assert.IsType<AddMana>(Assert.IsType<ActionCost>(Assert.Single(Assert.IsType<KeywordLine>(fixture.LowerAbility("cumulative upkeep—add {r}.", "Creature")).Keywords).Cost).Action);

    /// <summary>"Only during combat after blockers are declared": both halves, where the second went missing.</summary>
    [Theory]
    [InlineData("cast this spell only during combat after blockers are declared.", "After", "DeclareBlockers")]
    [InlineData("cast this spell only during combat before blockers are declared.", "Before", "DeclareBlockers")]
    [InlineData("cast this spell only during an opponent's turn after their upkeep step.", "After", "Upkeep")]
    public void Both_halves_of_a_time(string text, string kind, string phase)
    {
        var timings = Assert.IsType<ActivationLimits>(fixture.LowerAbility(text, "Instant")).Timings;
        Assert.Equal(["During", kind], timings.Select(x => x.Kind));
        Assert.Equal(phase, timings[1].Phase.Phase);
    }
}
