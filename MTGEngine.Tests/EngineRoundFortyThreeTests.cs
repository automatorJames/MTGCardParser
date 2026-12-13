using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The forty-third engine round: firebending.</summary>
public sealed class EngineRoundFortyThreeTests
{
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

    [Fact]
    public void FirebendingAddsRedManaWhenTheCreatureAttacks()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: true), new PassiveAgent(), 0);
        var azula = Put(game, Cards.Named("Azula, On the Hunt"), 0);
        Assert.Contains("Firebending", game.State.Object(azula).Card.Keywords);
        Assert.Contains(game.State.Object(azula).Card.Abilities, a => a is TriggeredAbility { Trigger: ObjectEvent { Events: ["Attacks"] }, Effect: Sequence { Steps: [AddMana, ManaDoesntEmpty, KeywordAction { Actions: [{ Keyword: "Firebend" }] }] } });

        // "Firebending 2 (whenever this creature attacks, add {r}{r}. this mana lasts until end of combat.)"
        game.PlayTurn(new PlayerId(0));

        Assert.Contains(game.Log, x => x is AttackersDeclared declared && declared.Attackers.Contains(azula));
        Assert.Equal(2, game.Log.OfType<ManaAdded>().Where(x => x.Player == new PlayerId(0) && x.Color == Color.Red).Sum(x => x.Amount));
        Assert.Contains(game.Log, x => x is ManaKept kept && kept.Player == new PlayerId(0));
    }
}
