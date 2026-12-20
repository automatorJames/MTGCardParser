using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// "At the beginning of each end step, if you put a counter on a creature this turn, investigate" (Lord Jyscal Guado) and
/// "raid (the fridge) — at the beginning of your second main phase, if you attacked this turn, put a +1/+1 counter on target
/// creature and create a food token" (Michelangelo, the Heart).
/// </summary>
public sealed class TimingCounterPutThisTurnTests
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
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new PassiveAgent(), 0);
        game.Emit(new TurnBegan(2, P0));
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

    static int Tokens(Game game, string subtype) => game.BattlefieldOf(0).Count(x => x.IsToken && x.Card.Subtypes.Contains(subtype));

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(-1, 0)]
    public void Lord_jyscal_investigates_after_you_put_a_counter_on_a_creature(int placer, int clues)
    {
        var game = Started();
        Put(game, Cards.Named("Lord Jyscal Guado"), 0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), 1);
        if (placer >= 0)
            game.Emit(new CountersChanged(bear, "+1/+1", 1, By: new PlayerId(placer)));
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(clues, Tokens(game, "Clue"));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Michelangelo_raids_the_fridge_after_you_attacked(bool attacked, int foods)
    {
        var game = Started();
        var michelangelo = Put(game, Cards.Named("Michelangelo, the Heart"), 0);
        if (attacked)
            game.Emit(new AttackersDeclared(P0, [michelangelo], System.Collections.Immutable.ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(michelangelo, TargetRef.Of(P1))));
        game.Emit(new StepBegan(Step.Main2, P0));
        Settle(game);

        Assert.Equal(foods, Tokens(game, "Food"));
    }
}
