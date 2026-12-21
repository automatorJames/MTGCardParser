using System.Collections.Immutable;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandThirtyTwoTests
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

    // Open judgement call: Search cast Karn, the Great Creator and used none of its abilities: rollouts score a +1 with
    // nothing to target about level with passing, so with one to use, passing isn't a candidate.
    [Fact]
    public void Search_uses_karns_plus_one()
    {
        var game = Start();
        var karn = Put(game, Cards.Named("Karn, the Great Creator"), P0, Zone.Hand);
        game.MoveToZone(karn, Zone.Battlefield);
        game.Emit(new PriorityGiven(P0));
        var options = game.LegalActions(P0);
        var search = new MTGEngine.Agents.Search.SearchAgent(new MTGEngine.Agents.Heuristics.HeuristicAgent(0), new MTGEngine.Agents.Search.SearchOptions(Rollouts: 8, Seed: 1, Parallelism: 1));

        var candidates = search.Candidates(game.State, options);
        Assert.Contains(candidates, i => options[i] is ActivateAbility a && a.Source == karn);
        Assert.DoesNotContain(candidates, i => options[i] is PassPriority);
    }
}
