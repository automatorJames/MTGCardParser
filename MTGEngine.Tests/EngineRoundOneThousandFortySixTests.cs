using System.Collections.Immutable;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandFortySixTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    static Game Start(IDecisionMaker first = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 30));
        var game = GameExtensions.Started(deck, deck, first ?? new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    /// <summary>Picks the most X offered, and the first of everything else.</summary>
    sealed class Greedy : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseNumber { Prompt: "Choose X" } number => new DecisionResponse(Number: number.Max),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
            YesNo => new DecisionResponse(Yes: true),
            _ => _rest.Decide(state, decision),
        };
    }

    // Batch 1046: Drown in the Loch was never offered with the opponent's 21-card graveyard and creatures to destroy: "its
    // controller's graveyard" is the target's controller's.
    [Fact]
    public void Drown_in_the_loch_counts_the_targets_controllers_graveyard()
    {
        var game = Start();
        Put(game, Cards.Basic("Island"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Swamp"), P0, Zone.Battlefield);
        var drown = Put(game, Cards.Named("Drown in the Loch"), P0, Zone.Hand);
        Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Battlefield);
        for (var n = 0; n < 3; n++)
            Put(game, Cards.Basic("Forest"), P1, Zone.Graveyard);
        game.Emit(new TurnBegan(2, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Emit(new PriorityGiven(P0));

        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == drown);
    }
}
