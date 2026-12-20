using System.Collections.Immutable;
using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// "Roll a d20. You create a number of treasure tokens equal to the result" (Ancient Copper Dragon): "the result" is what
/// the die came up.
/// </summary>
public sealed class RollResultTests
{
    static readonly PlayerId P0 = new(0);

    [Fact]
    public void Ancient_copper_dragon_makes_as_many_treasures_as_the_roll()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var trigger = Cards.Named("Ancient Copper Dragon").Abilities.OfType<TriggeredAbility>().Single();

        Interpreter.Execute(trigger.Effect, new EffectContext(game, P0, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));

        Assert.InRange(game.LastDieRoll, 1, 20);
        Assert.Equal(game.LastDieRoll, game.State.Battlefield.Count(x => x.IsToken && x.Card.Subtypes.Contains("Treasure")));
    }
}
