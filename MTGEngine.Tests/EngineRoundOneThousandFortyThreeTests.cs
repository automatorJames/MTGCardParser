using System.Collections.Immutable;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandFortyThreeTests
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

    // Batch 1043: Search played a second Otawara, Soaring City, lost one to the legend rule, and held Thespian's Stage.
    [Fact]
    public void A_second_legendary_land_isnt_played_with_another_land_in_hand()
    {
        var game = Start();
        Put(game, Cards.Named("Otawara, Soaring City"), P0, Zone.Battlefield);
        var second = Put(game, Cards.Named("Otawara, Soaring City"), P0, Zone.Hand);
        var stage = Put(game, Cards.Named("Thespian's Stage"), P0, Zone.Hand);
        game.Emit(new TurnBegan(2, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Emit(new PriorityGiven(P0));
        var options = game.LegalActions(P0);

        Assert.True(MTGEngine.Agents.Heuristics.Restraint.DuplicateLegend(game.State, P0, new PlayLand(second)));
        Assert.False(MTGEngine.Agents.Heuristics.Restraint.DuplicateLegend(game.State, P0, new PlayLand(stage)));
        var chosen = new MTGEngine.Agents.Heuristics.HeuristicAgent(1).Decide(game.State, new ChooseAction(P0, options)).Index;
        Assert.Equal(new PlayLand(stage), options[chosen]);
    }
}
