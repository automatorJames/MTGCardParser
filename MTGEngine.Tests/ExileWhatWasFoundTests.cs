using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// "Search your library for any number of artifact cards, exile them" (Myr Incubator) and "look at the top card of that
/// player's library, then exile it face down" (Klaw): what's exiled is the cards found or looked at, not the permanent
/// whose ability it is (SelfReferenceRepair).
/// </summary>
public sealed class ExileWhatWasFoundTests
{
    static readonly PlayerId P0 = new(0);

    sealed class Agent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, P0, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, P0);
        return id;
    }

    [Fact]
    public void Myr_incubator_exiles_the_artifacts_found_and_makes_that_many_myr()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new Agent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < 6; i++)
            Put(game, Cards.Basic("Island"));
        var incubator = Put(game, Cards.Named("Myr Incubator"));
        var found = new[] { Put(game, Cards.Named("Ornithopter"), Zone.Library), Put(game, Cards.Named("Ornithopter"), Zone.Library) };
        game.Emit(new SummoningSicknessCleared(P0));

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == incubator), P0);
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
            game.ResolveStack();

        Assert.All(found, id => Assert.Equal(Zone.Exile, game.State.Object(id).Zone));
        Assert.Equal(2, game.State.Battlefield.Count(x => x.IsToken && x.Card.Subtypes.Contains("Myr")));
    }
}
