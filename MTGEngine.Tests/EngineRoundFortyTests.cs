using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The fortieth engine round: venture into the dungeon (Lost Mine of Phandelver), completing it, and "as long as you've completed a dungeon".</summary>
public sealed class EngineRoundFortyTests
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
        GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 20)), Cards.DeckOf("B", (Cards.Basic("Forest"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);

    static readonly KeywordAction Venture = new([new KeywordInstance("Venture")]);

    [Fact]
    public void EnteringTheDungeonStartsAtTheCaveEntrance()
    {
        var game = Started();
        Put(game, Cards.Named("Veteran Dungeoneer"), 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();

        Assert.Equal(1, game.P0().DungeonRoom);
        Assert.Equal("Cave Entrance", Game.DungeonRoomName(1));
        Assert.Contains(game.Log, x => x is Scryed scryed && scryed.Player == new PlayerId(0));
    }

    [Fact]
    public void VenturingThroughTheDungeonCompletesIt()
    {
        var game = Started();
        var source = Put(game, Cards.Named("Veteran Dungeoneer"), 0);
        var ctx = new EffectContext(game, new PlayerId(0), source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
        var hand = game.P0().Hand.Count;

        Interpreter.Execute(Venture, ctx);
        Interpreter.Execute(Venture, ctx);
        // The second room is a goblin lair or the mine tunnels: a token either way.
        Assert.Contains(game.P0().DungeonRoom, new[] { 2, 3 });
        Assert.Single(game.BattlefieldOf(0), x => x.Card.IsToken);

        Interpreter.Execute(Venture, ctx);
        Assert.Contains(game.P0().DungeonRoom, new[] { 4, 5, 6 });
        Assert.Equal(0, game.P0().DungeonsCompleted);

        // The temple: draw a card, and the dungeon is complete.
        Interpreter.Execute(Venture, ctx);
        Assert.Equal(0, game.P0().DungeonRoom);
        Assert.Equal(1, game.P0().DungeonsCompleted);
        Assert.Equal(hand + 1, game.P0().Hand.Count);
        Assert.Contains(game.Log, x => x is DungeonCompleted completed && completed.Player == new PlayerId(0));

        // Venturing again starts a new dungeon.
        Interpreter.Execute(Venture, ctx);
        Assert.Equal(1, game.P0().DungeonRoom);
    }

    [Fact]
    public void NadaarPumpsOthersOnceADungeonIsComplete()
    {
        var game = Started();
        var nadaar = Put(game, Cards.Named("Nadaar, Selfless Paladin"), 0);
        var knight = Put(game, Cards.Vanilla("Knight", "{1}{W}", 2, 2), 0);
        Assert.Contains(Cards.Named("Nadaar, Selfless Paladin").Abilities, a => a is StaticAbility { While: Happened { Event: PlayerAction { Action: "CompletedADungeon" } } });
        Assert.Equal(2, Characteristics.Of(game.State, game.State.Object(knight)).Power);

        var ctx = new EffectContext(game, new PlayerId(0), nadaar, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
        for (var i = 0; i < 4; i++)
            Interpreter.Execute(Venture, ctx);

        Assert.Equal(1, game.P0().DungeonsCompleted);
        // +1/+1 from Nadaar, on top of any counter the storeroom put on it; Nadaar itself gets only its counters.
        Assert.Equal(3 + game.State.Object(knight).CountersOf("+1/+1"), Characteristics.Of(game.State, game.State.Object(knight)).Power);
        Assert.Equal(3 + game.State.Object(nadaar).CountersOf("+1/+1"), Characteristics.Of(game.State, game.State.Object(nadaar)).Power);
    }
}
