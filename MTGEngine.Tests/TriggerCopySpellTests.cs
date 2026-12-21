using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>"Whenever you copy an instant spell": a copy made of a spell, not a spell cast.</summary>
public sealed class TriggerCopySpellTests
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

    static void Cast(Game game, ObjectId card)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == card), P0);
        Settle(game);
    }

    static void Mountains(Game game, int count)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic("Mountain"), 0);
    }

    [Fact]
    public void Kalamax_grows_when_you_copy_an_instant_not_when_you_cast_one()
    {
        var game = Started();
        var kalamax = Put(game, Cards.Named("Kalamax, the Stormsire"), 0);
        Mountains(game, 1);
        foreach (var _ in Enumerable.Range(0, 2))
            Put(game, Cards.Basic("Island"), 0);
        Settle(game);

        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        var twincast = Put(game, Cards.Named("Twincast"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == shock), P0);
        game.CheckStateAndTriggers();
        Assert.Equal(0, game.State.Object(kalamax).CountersOf("+1/+1"));

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == twincast), P0);
        Settle(game);
        Assert.Equal(1, game.State.Object(kalamax).CountersOf("+1/+1"));
        Assert.Equal(16, game.State.Player(P1).Life);
    }
}
