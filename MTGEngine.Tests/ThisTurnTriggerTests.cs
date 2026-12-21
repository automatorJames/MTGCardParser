using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Harsh Justice: "this turn, whenever an attacking creature deals combat damage to you, it deals that much damage to its
/// controller": a triggered ability that lasts the turn, its "it" the creature that dealt the damage.
/// </summary>
public sealed class ThisTurnTriggerTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    [Fact]
    public void Harsh_justice_reflects_combat_damage_to_the_attackers_controller()
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Plains"), 30));
        var game = GameExtensions.Started(deck, deck, new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new TurnBegan(2, P1));
        ObjectId Put(CardDefinition card, PlayerId owner, Zone zone)
        {
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
            if (zone != Zone.Hand)
                game.MoveToZone(id, zone, owner);
            game.Emit(new SummoningSicknessCleared(owner));
            return id;
        }
        for (var n = 0; n < 3; n++)
            Put(Cards.Basic("Plains"), P0, Zone.Battlefield);
        var brute = Put(Cards.Vanilla("Brute", "{1}{R}", 3, 3), P1, Zone.Battlefield);
        var justice = Put(Cards.Named("Harsh Justice"), P0, Zone.Hand);

        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new AttackersDeclared(P1, [brute]));
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        var cast = game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == justice).ToList();
        Assert.NotEmpty(cast);
        game.Take(cast[0], P0);
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }

        var (mine, theirs) = (game.State.Player(P0).Life, game.State.Player(P1).Life);
        game.DealDamage(brute, TargetRef.Of(P0), 3, combat: true);
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
        Assert.Equal(mine - 3, game.State.Player(P0).Life);
        Assert.Equal(theirs - 3, game.State.Player(P1).Life);
    }
}
