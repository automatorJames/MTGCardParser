using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// "Exile that many cards from the top of your library. Until end of turn, you may cast spells from among those exiled cards"
/// (Dream Pillager): the cards exiled are castable this turn, and not the next.
/// </summary>
public sealed class TimingCastFromExiledTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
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

    [Fact]
    public void Dream_pillager_lets_you_cast_the_exiled_cards_this_turn()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new TurnBegan(2, P0));
        game.Emit(new StepBegan(Step.CombatDamage, P0));
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        var pillager = Put(game, Cards.Named("Dream Pillager"), 0);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Library);
        game.Emit(new DamageDealt(pillager, TargetRef.Of(P1), 1, true));
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(shock).Zone);

        game.Emit(new StepBegan(Step.Main2, P0));
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == shock);

        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(4, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == shock);
    }
}
