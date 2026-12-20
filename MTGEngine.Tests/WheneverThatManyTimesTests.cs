using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>"Investigate that many times" after a trigger with an amount: the combat damage dealt, the counters put on.</summary>
public sealed class WheneverThatManyTimesTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new EagerAgent(), 0);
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

    static int Clues(Game game) => game.BattlefieldOf(0).Count(x => x.Card.Subtypes.Contains("Clue"));

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void Piper_investigates_once_for_each_point_of_combat_damage(int damage)
    {
        var game = Started();
        var piper = Put(game, Cards.Named("Piper Wright, Publick Reporter"), 0);

        game.Emit(new DamageDealt(piper, TargetRef.Of(P1), damage, Combat: true));
        Settle(game);

        Assert.Equal(damage, Clues(game));
    }

    [Fact]
    public void Lonis_investigates_once_for_each_counter_put_on_it()
    {
        var game = Started();
        var lonis = Put(game, Cards.Named("Lonis, Genetics Expert"), 0);

        game.Emit(new CountersChanged(lonis, "+1/+1", 2, P0));
        Settle(game);

        Assert.Equal(2, Clues(game));
    }
}
