using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// "Target opponent skips all combat phases of their next turn" (Empty City Ruse, False Peace): that player's next turn has no
/// combat, the turns around it do. And "if an opponent would begin an extra turn, that player skips that turn instead"
/// (Stranglehold) holds only for opponents.
/// </summary>
public sealed class FixedSkipCombatsTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => !x.IsPlayer || x.Player != new PlayerId(0)).Take(Math.Max(1, targets.Min))),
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
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new EagerAgent(), 0);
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

    static int CombatsSkipped(Game game, PlayerId player) => game.Log.Count(x => x is StepSkipped { Step: Step.BeginCombat } skipped && skipped.Player == player);

    [Fact]
    public void OnlyThatPlayersNextTurnHasNoCombat()
    {
        var game = Started();
        Put(game, Cards.Basic("Plains"), 0);
        var ruse = Put(game, Cards.Named("Empty City Ruse"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == ruse), P0);
        Settle(game);

        game.PlayTurn(P1);
        Assert.Equal(1, CombatsSkipped(game, P1));
        game.PlayTurn(P0);
        Assert.Equal(0, CombatsSkipped(game, P0));
        game.PlayTurn(P1);
        Assert.Equal(1, CombatsSkipped(game, P1));
    }

    [Fact]
    public void StrangleholdSkipsOnlyAnOpponentsExtraTurn()
    {
        var game = Started();
        Put(game, Cards.Named("Stranglehold"), 0);
        var ability = Assert.Single(Characteristics.ActiveStatics(game.State), x => x.Effect is Skip { Event: "ExtraTurn" });
        var ctx = EffectContext.Snapshot(game.State, P0, ability.Source.Id);

        var skipped = Resolver.Players(((Skip)ability.Effect).Player, ctx);

        Assert.Equal([P1], skipped);
    }
}
