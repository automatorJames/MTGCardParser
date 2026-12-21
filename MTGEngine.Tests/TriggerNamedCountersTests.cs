using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>Counters the grammar didn't know by name: "put a promotion counter on her. then if there are three or more promotion counters on her…" (Beckett Mariner), "a rally counter" (Aligned Heart), "a sin counter" (The Darkhold).</summary>
public sealed class TriggerNamedCountersTests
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

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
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

    static readonly TokenSpec Soldier = new(Types: ["Creature"], Subtypes: ["Soldier"], Power: new Fixed(1), Toughness: new Fixed(1));

    [Fact]
    public void Beckett_is_promoted_on_the_third_tap()
    {
        var game = Started();
        var beckett = Put(game, Cards.Named("Beckett Mariner, Impetuous Ensign"), 0);
        Settle(game);

        foreach (var _ in Enumerable.Range(0, 2))
        {
            game.Tap(beckett);
            Settle(game);
            game.Untap(beckett);
        }
        Assert.Equal(2, game.State.Object(beckett).CountersOf("promotion"));
        Assert.Equal(20, game.State.Player(P1).Life);

        game.Tap(beckett);
        Settle(game);
        Assert.Equal(0, game.State.Object(beckett).CountersOf("promotion"));
        Assert.Equal(18, game.State.Player(P1).Life);
    }
}
