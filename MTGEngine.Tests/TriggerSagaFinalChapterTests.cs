using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>"Whenever the final chapter ability of a saga you control triggers" and "… resolves": only the last chapter, and "that saga" is the saga.</summary>
public sealed class TriggerSagaFinalChapterTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Aims at the opponent where it can, says yes, and picks the largest number.</summary>
    sealed class FaceAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.OrderBy(x => x.IsPlayer && x.Player == P1 ? 0 : 1).Take(Math.Max(1, targets.Min))),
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
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new FaceAgent(), new FaceAgent(), 0);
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

    static int Angels(Game game) => game.BattlefieldOf(0).Count(x => x.Card.Subtypes.Contains("Angel"));

    [Fact]
    public void The_boon_makes_an_angel_for_the_final_chapter_only()
    {
        var game = Started();
        Put(game, Cards.Named("Historian's Boon"), 0);
        var saga = Put(game, Cards.Named("History of Benalia"), 0);
        Settle(game);
        Assert.Equal(1, game.State.Object(saga).CountersOf("lore"));
        Assert.Equal(0, Angels(game));

        game.Emit(new CountersChanged(saga, "lore", 1, P0));
        Settle(game);
        Assert.Equal(0, Angels(game));

        game.Emit(new CountersChanged(saga, "lore", 1, P0));
        Settle(game);
        Assert.Equal(1, Angels(game));
    }

    [Fact]
    public void Narci_drains_the_sagas_mana_value_as_its_final_chapter_resolves()
    {
        var game = Started();
        Put(game, Cards.Named("Narci, Fable Singer"), 0);
        var saga = Put(game, Cards.Named("History of Benalia"), 0);
        Settle(game);
        game.Emit(new CountersChanged(saga, "lore", 1, P0));
        Settle(game);
        Assert.Equal(20, game.State.Player(P1).Life);

        game.Emit(new CountersChanged(saga, "lore", 1, P0));
        Settle(game);
        Assert.Equal(17, game.State.Player(P1).Life);
        Assert.Equal(23, game.State.Player(P0).Life);
    }

    [Fact]
    public void An_opponents_saga_doesnt_count()
    {
        var game = Started();
        Put(game, Cards.Named("Historian's Boon"), 0);
        var saga = Put(game, Cards.Named("History of Benalia"), 1);
        Settle(game);
        game.Emit(new CountersChanged(saga, "lore", 2, P1));
        Settle(game);
        Assert.Equal(0, Angels(game));
    }
}
