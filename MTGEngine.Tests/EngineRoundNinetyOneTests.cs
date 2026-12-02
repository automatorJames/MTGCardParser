using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The ninety-first engine round: more player events (a land played, noncombat damage, surveilling, cycling another card), attachment events, and standing unpreventable damage.</summary>
public sealed class EngineRoundNinetyOneTests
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

    static Game Started(string land, int lands = 4)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic(land), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        for (var i = 0; i < lands; i++)
            Put(game, Cards.Basic(land), 0);
        return game;
    }

    [Fact]
    public void AnOpponentPlayingALandTriggers()
    {
        // Burgeoning: "whenever an opponent plays a land, you may put a land card from your hand onto the battlefield."
        var game = Started("Forest", 1);
        Put(game, Cards.Named("Burgeoning"), 0);
        var mine = Put(game, Cards.Basic("Forest"), 0, Zone.Hand);
        var theirs = Put(game, Cards.Basic("Plains"), 1, Zone.Hand);
        game.MoveToZone(theirs, Zone.Battlefield, new PlayerId(1));
        game.Emit(new LandPlayed(new PlayerId(1), theirs));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(mine).Zone);
    }

    [Fact]
    public void NoncombatDamageToAnOpponentTriggersButCombatDamageDoesNot()
    {
        // Chandra's Spitfire, a 1/3: "whenever an opponent is dealt noncombat damage, this creature gets +3/+0 until end of turn."
        var game = Started("Mountain");
        var spitfire = Put(game, Cards.Named("Chandra's Spitfire"), 0);
        game.Emit(new DamageDealt(null, TargetRef.Of(new PlayerId(1)), 2, true));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(1, Characteristics.Of(game.State, game.State.Object(spitfire)).Power);

        game.Emit(new DamageDealt(null, TargetRef.Of(new PlayerId(1)), 2, false));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(4, Characteristics.Of(game.State, game.State.Object(spitfire)).Power);
    }

    [Fact]
    public void AnAuraBecomingAttachedTriggers()
    {
        // Bramble Elemental: "whenever an aura becomes attached to this creature, create two 1/1 green saproling creature tokens."
        var game = Started("Forest");
        var elemental = Put(game, Cards.Named("Bramble Elemental"), 0);
        var ordeal = Put(game, Cards.Named("Ordeal of Nylea"), 0);
        game.Emit(new Attached(ordeal, elemental));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(2, game.BattlefieldOf(0).Count(x => x.IsToken && x.Card.Subtypes.Contains("Saproling")));
    }
}
