using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>"Sliver creatures you control have 'when this creature enters, it deals 1 damage … and you gain 1 life'": the last clause is the granted trigger's, done each time it triggers, not once as the line resolves.</summary>
public sealed class GrantedTriggerTailTests
{
    [Theory]
    [InlineData("Lavabelly Sliver", typeof(GainLife))]
    [InlineData("Bio-Asset Allocator", typeof(GainLife))]
    [InlineData("Voltaic Whip", typeof(LoseLife))]
    public void The_and_clause_is_inside_the_granted_trigger(string card, Type tail)
    {
        var grant = MTGRulesIR.Lowering.NodeWalker.Nodes(Cards.Named(card).Abilities.OfType<StaticAbility>().Single()).OfType<GrantAbility>().Single();
        var steps = Assert.IsType<Sequence>(Assert.IsType<TriggeredAbility>(grant.Ability).Effect).Steps;
        Assert.IsType(tail, steps[^1]);
        Assert.DoesNotContain(Cards.Named(card).Abilities, x => x is EffectLine);
        if (steps[^1] is LoseLife lose)
            Assert.Equal(PlayerKind.You, Assert.IsType<PlayerSelector>(lose.Player).Kind);
    }
}
