using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// "At the beginning of your upkeep, distribute two +1/+1 counters among up to two target creatures. Then if you're the monarch,
/// double the number of +1/+1 counters on each creature you control" (Court of Garenbrig): the counters split between the targets
/// chosen, none needed, then doubled while you're the monarch.
/// </summary>
public sealed class DistributeUpToTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Picks(int count) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.IsObject && state.Object(x.Object.Value)?.Controller == P0).Take(count)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    [Theory]
    [InlineData(2, true, 2)]
    [InlineData(1, true, 4)]
    [InlineData(2, false, 1)]
    [InlineData(0, true, 0)]
    public void Court_of_garenbrig_splits_then_doubles_for_the_monarch(int targets, bool monarch, int onFirst)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 30));
        var game = GameExtensions.Started(deck, deck, new Picks(targets), new PassiveAgent(), 0);
        ObjectId Put(CardDefinition card)
        {
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
            game.MoveToZone(id, Zone.Battlefield, P0);
            return id;
        }
        var first = Put(Cards.Vanilla("Ox", "{1}{W}", 2, 4));
        var second = Put(Cards.Vanilla("Ox", "{1}{W}", 2, 4));
        Put(Cards.Named("Court of Garenbrig"));
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
        if (!monarch)
            game.Emit(new BecameMonarch(P1));

        game.Emit(new StepBegan(Step.Upkeep, P0));
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }

        Assert.Equal(onFirst, game.State.Object(first).CountersOf("+1/+1"));
        Assert.Equal(targets == 2 ? onFirst : 0, game.State.Object(second).CountersOf("+1/+1"));
    }
}
