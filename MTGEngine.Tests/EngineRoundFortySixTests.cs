using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The forty-sixth engine round: rooms, whose doors unlock as a half is cast or later for its cost.</summary>
public sealed class EngineRoundFortySixTests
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

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        for (var i = 0; i < 7; i++)
            Put(game, Cards.Basic("Swamp"), 0);
        return game;
    }

    [Fact]
    public void CastingARoomUnlocksThatDoorAndTheOtherCanBeUnlockedLater()
    {
        var game = Started();
        var tracker = Put(game, Cards.Named("Entity Tracker"), 0);
        var room = Put(game, Cards.Named("Derelict Attic // Widow's Walk"), 0, Zone.Hand);
        var hand = game.P0().Hand.Count;

        // The front half, Derelict Attic: "when you unlock this door, you draw two cards and you lose 2 life."
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == room && x.Alternative == -1), new PlayerId(0));
        game.ResolveStack();
        var permanent = game.State.Object(room);
        Assert.Equal(Zone.Battlefield, permanent.Zone);
        Assert.Equal("Front", permanent.Chosen(Game.DoorsChoice));
        Assert.False(Game.FullyUnlocked(permanent));
        // Two from the door, and one from the eerie tracker seeing an enchantment enter.
        Assert.Equal(hand - 1 + 2 + 1, game.P0().Hand.Count);
        Assert.Equal(18, game.P0().Life);
        // Widow's Walk's trigger isn't the room's yet.
        Assert.Single(Characteristics.AbilitiesOf(game.State, permanent).OfType<TriggeredAbility>());

        // Unlocking the other door: a sorcery-speed action for {3}{B}; the eerie tracker sees the room fully unlocked.
        var unlock = Assert.Single(game.LegalActions(new PlayerId(0)).OfType<UnlockDoor>());
        Assert.Equal(room, unlock.Room);
        game.Take(unlock, new PlayerId(0));
        game.CheckStateAndTriggers();
        game.ResolveStack();

        permanent = game.State.Object(room);
        Assert.True(Game.FullyUnlocked(permanent));
        Assert.Contains(Cards.Named("Derelict Attic // Widow's Walk").Back.Abilities.OfType<TriggeredAbility>().First(), Characteristics.AbilitiesOf(game.State, permanent));
        Assert.Contains(game.Log, x => x is DoorUnlocked { Fully: true });
        Assert.Contains(game.Log, x => x is Triggered triggered && triggered.Item.Source == tracker);
        Assert.Empty(game.LegalActions(new PlayerId(0)).OfType<UnlockDoor>());
        Assert.Equal(7, game.Log.OfType<TappedForMana>().Count());
    }
}
