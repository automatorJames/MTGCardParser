using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>"The number of counters among creatures target player controls" (Ferrafor, Young Yew), "time counters among permanents you control" (Kate Stewart): every counter of the group's members, added up.</summary>
public sealed class CountersAmongTests
{
    static readonly PlayerId P0 = new(0);

    sealed class PicksYou : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.IsPlayer && x.Player == P0).Take(1)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, P0);
        return id;
    }

    [Fact]
    public void Ferrafor_makes_a_saproling_for_each_counter_among_your_creatures()
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 30));
        var game = GameExtensions.Started(deck, deck, new PicksYou(), new PassiveAgent(), 7);
        game.Emit(new StepBegan(Step.Main1, P0));
        var bear = Put(game, Cards.Named("Grizzly Bears"));
        var other = Put(game, Cards.Named("Grizzly Bears"));
        game.Emit(new CountersChanged(bear, "+1/+1", 2));
        game.Emit(new CountersChanged(other, "-1/-1", 1));

        Put(game, Cards.Named("Ferrafor, Young Yew"));
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }

        Assert.Equal(3, game.State.Battlefield.Count(x => x.IsToken && x.Card.Subtypes.Contains("Saproling")));
    }
}
