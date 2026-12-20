using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>"Whenever you get one or more {e}, this enchantment deals that much damage to any target" (Aether Revolt): the player event, without its reminder text.</summary>
public sealed class EnergyGainedTriggerTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class AimsAtOpponent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.IsPlayer && x.Player == P1).Take(1)),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    [Fact]
    public void Aether_revolt_deals_damage_equal_to_the_energy_gotten()
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 30));
        var game = GameExtensions.Started(deck, deck, new AimsAtOpponent(), new PassiveAgent(), 7);
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, Cards.Named("Aether Revolt"), P0, P0, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, P0);

        game.Emit(new EnergyChanged(P0, 2));
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }

        Assert.Equal(18, game.State.Player(P1).Life);
        // Spending energy isn't getting it.
        game.Emit(new EnergyChanged(P0, -1));
        game.CheckStateAndTriggers();
        Assert.Empty(game.State.Stack);
    }
}
