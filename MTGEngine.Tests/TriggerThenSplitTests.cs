using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>"Whenever you attack, draw a card, then discard a card": the "then" step belongs to the trigger, not done at once beside a delayed trigger for the first step.</summary>
public sealed class TriggerThenSplitTests
{
    static TriggeredAbility Trigger(string card) =>
        Cards.Named(card).Abilities.Select(a => a is FlavorAbility { Ability: var inner } ? inner : a).OfType<TriggeredAbility>().First(x => x.Effect is Sequence);

    [Theory]
    [InlineData("Boosted Sloop")]
    [InlineData("Temmet, Naktamun's Will")]
    public void Draw_then_discard_is_all_the_triggers(string card)
    {
        var trigger = Trigger(card);
        Assert.Collection(((Sequence)trigger.Effect).Steps, x => Assert.IsType<Draw>(x), x => Assert.IsType<Discard>(x));
        Assert.DoesNotContain(Cards.Named(card).Abilities, x => x is EffectLine);
    }

    [Theory]
    [InlineData("Sierra, Nuka's Biggest Fan")]
    [InlineData("Curse of Vengeance")]
    public void A_where_x_is_trigger_is_a_trigger_not_a_line(string card)
    {
        Assert.Contains(Cards.Named(card).Abilities, x => x is TriggeredAbility { Effect: LetVariable });
        Assert.DoesNotContain(Cards.Named(card).Abilities, x => x is EffectLine);
    }

    [Fact]
    public void Champions_from_beyond_scries_then_draws_when_four_attack()
    {
        var trigger = Trigger("Champions from Beyond");
        Assert.IsType<PlayerAction>(trigger.Trigger);
        Assert.Collection(((Sequence)trigger.Effect).Steps, x => Assert.IsType<KeywordAction>(x), x => Assert.IsType<Draw>(x));
    }
}
