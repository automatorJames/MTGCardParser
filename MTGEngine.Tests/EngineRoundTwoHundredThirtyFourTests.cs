using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and thirty-four: exerting only once each turn (override batch 129).
/// </summary>
public sealed class EngineRoundTwoHundredThirtyFourTests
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

    static Game Started() =>
        GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: true), new PassiveAgent(), 0);

    [Fact]
    public void CombatCelebrantExertsForAnExtraCombatWithTheOthersUntapped()
    {
        var game = Started();
        var celebrant = Put(game, Cards.Named("Combat Celebrant"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);

        game.PlayTurn(new PlayerId(0));

        Assert.Single(game.Log, x => x is KeywordActionTaken { Keyword: "Exert" } exerted && exerted.Object == celebrant);
        var attacks = game.Log.OfType<AttackersDeclared>().Where(x => x.Player == new PlayerId(0)).ToList();
        Assert.Equal(2, attacks.Count);
        Assert.Contains(bear, attacks[1].Attackers);
        Assert.DoesNotContain(celebrant, attacks[1].Attackers);
    }

    [Fact]
    public void CombatCelebrantIsntExertedASecondTimeInTheExtraCombat()
    {
        // With vigilance it can attack again in the extra combat, but it has already been exerted this turn: no third combat.
        var game = Started();
        var celebrant = Put(game, Cards.Named("Combat Celebrant"), 0);
        game.Emit(new TemporaryEffectAdded(new TemporaryEffect(celebrant, 0, 0, ["Vigilance"], null)));

        game.PlayTurn(new PlayerId(0));

        Assert.Single(game.Log, x => x is KeywordActionTaken { Keyword: "Exert" } exerted && exerted.Object == celebrant);
        var attacks = game.Log.OfType<AttackersDeclared>().Where(x => x.Player == new PlayerId(0)).ToList();
        Assert.Equal(2, attacks.Count);
        Assert.All(attacks, x => Assert.Contains(celebrant, x.Attackers));
    }
}
