namespace MTGRulesIR.Tests;

/// <summary>Triggers on either of two events, of two permanents or two kinds of spell, and what is said of the spell or source (Rules.Events).</summary>
[Collection(nameof(GrammarCollection))]
public sealed class EventTests(GrammarFixture fixture)
{
    Event Trigger(string text, string types = "Creature") => Assert.IsType<TriggeredAbility>(fixture.LowerAbility(text, types)).Trigger;

    [Theory]
    [InlineData("when a player casts a spell or a creature attacks, draw a card.", typeof(SpellCastEvent), typeof(ObjectEvent))]
    [InlineData("whenever a creature you control dies or a planeswalker you control enters, draw a card.", typeof(ObjectEvent), typeof(ObjectEvent))]
    [InlineData("whenever you play a land from exile or cast a spell from exile, draw a card.", typeof(PlayerAction), typeof(SpellCastEvent))]
    public void Either_of_two_events(string text, Type first, Type second) =>
        Assert.Equal([first, second], Assert.IsType<EitherEvent>(Trigger(text)).Events.Select(x => x.GetType()));

    /// <summary>"Attacks or becomes the target of a spell": the second event is the same creature's.</summary>
    [Fact]
    public void The_second_event_takes_the_first_ones_subject()
    {
        var events = Assert.IsType<EitherEvent>(Trigger("whenever this creature attacks or becomes the target of a spell, draw a card.")).Events;
        var target = Assert.IsType<ObjectEvent>(events[1]);
        Assert.IsType<Self>(target.Subject);
        Assert.Equal("Spell", target.By);
    }

    [Fact]
    public void Either_of_two_permanents()
    {
        var trigger = Assert.IsType<ObjectEvent>(Trigger("whenever enchanted creature or another modified creature you control dies, draw a card.", "Enchantment"));
        Assert.Equal(["Dies"], trigger.Events);
        Assert.Equal(2, Assert.IsType<Union>(trigger.Subject).Members.Count);
    }

    [Theory]
    [InlineData("whenever an opponent attacks you with two or more creatures, draw a card.")]
    [InlineData("whenever an opponent attacks a planeswalker you control with one or more creatures, draw a card.")]
    public void Whom_they_attack(string text) =>
        Assert.Contains(NodeWalker.Nodes(Trigger(text)), x => x is InCombatWith { Relation: "Attacking" });

    /// <summary>What is said of the spell is either in the trigger or marked as unread; it never goes missing.</summary>
    [Theory]
    [InlineData("whenever you cast a spell with a single target, draw a card.")]
    [InlineData("whenever you cast a spell during your main phase, draw a card.")]
    [InlineData("whenever you cast a spell that's exactly two colors, draw a card.")]
    [InlineData("whenever you cast a spell using teamwork, draw a card.")]
    public void What_is_said_of_the_spell_is_kept(string text)
    {
        var filter = Assert.IsType<ObjectSelector>(Assert.IsType<SpellCastEvent>(Trigger(text)).Spell).Filter;
        Assert.True(filter.Qualifiers is { Count: > 0 } || filter.With is { Count: > 0 });
    }

    [Theory]
    [InlineData("whenever a source you control deals noncombat damage to an opponent, draw a card.", "DealsNoncombatDamageToAnOpponent")]
    [InlineData("whenever an instant or sorcery spell you control deals damage to an opponent, draw a card.", "DealsDamageToAnOpponent")]
    [InlineData("whenever a creature you control dies or is put into exile, draw a card.", "IsPutIntoExileFromTheBattlefield")]
    [InlineData("whenever this vehicle becomes crewed, draw a card.", "BecomesCrewed")]
    [InlineData("when you discard this card, draw a card.", "Discarded")]
    public void What_happens(string text, string named) =>
        Assert.Contains(named, Assert.IsType<ObjectEvent>(Trigger(text)).Events);
}
