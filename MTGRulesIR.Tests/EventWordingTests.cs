namespace MTGRulesIR.Tests;

/// <summary>Events that a trigger waits for, with shapes of their own.</summary>
[Collection(nameof(GrammarCollection))]
public sealed class EventWordingTests(GrammarFixture fixture)
{
    TriggeredAbility Trigger(string when) => Assert.IsType<TriggeredAbility>(fixture.LowerAbility(when + ", you draw a card.", "Creature"));

    T When<T>(string when) where T : Event => Assert.IsType<T>(Trigger(when).Trigger);

    [Theory]
    [InlineData("whenever a source you control deals 5 or more damage to a player", 5, true)]
    [InlineData("whenever {this} deals 4 or more damage", 4, false)]
    [InlineData("whenever this creature is dealt 3 or more damage", 3, true)]
    [InlineData("whenever an opponent is dealt 3 or more damage by a single source", 3, true)]
    public void So_much_damage(string when, int amount, bool toSomeone)
    {
        var portion = Assert.Single(Assert.IsType<DealDamage>(When<EffectEvent>(when).Effect).Portions);
        var bound = Assert.IsType<Bound>(portion.Amount);
        Assert.Equal((new Fixed(amount), Comparison.GreaterOrEqual, toSomeone), (bound.Value, bound.Comparison, portion.To is not null));
    }

    [Theory]
    [InlineData("whenever you sacrifice a permanent during your turn", false)]
    [InlineData("whenever you draw a card during an opponent's turn", true)]
    public void In_somebodys_turn(string when, bool theirs)
    {
        var trigger = Trigger(when);
        Assert.IsType<EffectEvent>(trigger.Trigger);
        Assert.Equal(theirs, Assert.IsType<ItsPhase>(trigger.If).Negated);
    }

    /// <summary>A player's event has room for the turn itself.</summary>
    [Fact]
    public void Gaining_life_in_your_turn()
    {
        var trigger = Trigger("whenever you gain life during your turn");
        Assert.Equal(("DuringYourTurn", null), (Assert.IsType<PlayerEvent>(trigger.Trigger).Timing, trigger.If));
    }

    /// <summary>Outside a trigger the turn mustn't go missing.</summary>
    [Fact]
    public void Losing_life_in_your_turn_as_a_replacement() =>
        Assert.DoesNotContain(NodeWalker.Nodes(fixture.LowerAbility("if an opponent would lose life during your turn, they lose twice that much life instead.", "Creature")), x => x is Replacement { Duration: null });

    [Theory]
    [InlineData("whenever you activate a ninjutsu ability", "Ninjutsu")]
    [InlineData("whenever you activate a power-up ability", "PowerUp")]
    [InlineData("whenever you activate a cycling ability", "Cycling")]
    public void Abilities_of_one_kind(string when, string kind) =>
        Assert.Equal(kind, Assert.Single(Assert.IsType<ObjectSelector>(When<PlayerAction>(when).What).Filter.Qualifiers).Quality);

    [Fact]
    public void Exhaust_abilities_stay_the_players_event() => Assert.Equal("ActivatesExhaustAbility", When<PlayerEvent>("whenever you activate an exhaust ability").Event);

    [Theory]
    [InlineData("whenever a permanent you control transforms into a non-human creature", "Transforms")]
    [InlineData("whenever one or more lands enter under an opponent's control without being played", "EntersWithoutBeingPlayed")]
    [InlineData("whenever a creature you control attacking causes a triggered ability of that creature to trigger", "AttackingCausesItsTrigger")]
    [InlineData("whenever a creature entering under an opponent's control causes a triggered ability of that creature to trigger", "EnteringCausesItsTrigger")]
    [InlineData("whenever a spell or ability an opponent controls destroys a noncreature permanent you control", "Destroyed")]
    [InlineData("whenever you tap a permanent for {c}", "IsTappedForColorlessMana")]
    [InlineData("whenever an artifact becomes tapped or a player activates an artifact's ability without {t} in its activation cost", "BecomesTappedOrNonTapAbilityActivated")]
    public void What_happens_to_permanents(string when, string happened) => Assert.Equal([happened], When<ObjectEvent>(when).Events);

    [Fact]
    public void As_soon_as_it_has_so_many_counters() => Assert.IsType<HasCountersCondition>(When<ConditionEvent>("when this land has eight charge counters on it").Condition);

    [Theory]
    [InlineData("when you cast this spell from your hand", false)]
    [InlineData("when you cast this spell from anywhere other than exile", true)]
    public void Where_this_is_cast_from(string when, bool not) => Assert.Equal(not, Trigger(when).If is Not);

    [Fact]
    public void Several_characteristics_alike()
    {
        var spell = Assert.IsType<ObjectSelector>(When<SpellCastEvent>("whenever you cast a spell with power, toughness, or mana value 4").Spell);
        Assert.Equal(["Power", "Toughness", "ManaValue"], Assert.Single(spell.Filter.With.OfType<CharacteristicBound>()).Characteristics);
    }
}
