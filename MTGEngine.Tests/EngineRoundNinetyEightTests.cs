using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The ninety-eighth engine round: entering from a graveyard, the cleanup step as a phase, venture as a spell line, sources of the colour of your choice, "this combat" requirements.</summary>
public sealed class EngineRoundNinetyEightTests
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
    public void APermanentEnteringFromAGraveyardTriggers()
    {
        // River Kelpie: "whenever this creature or another permanent enters from a graveyard, draw a card."
        var game = Started("Island");
        Put(game, Cards.Named("River Kelpie"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1, Zone.Graveyard);
        var hand = game.P0().Hand.Count;
        game.MoveToZone(bear, Zone.Battlefield, new PlayerId(1));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(hand + 1, game.P0().Hand.Count);

        // Entering from the hand is not entering from a graveyard.
        var wolf = Put(game, Cards.Vanilla("Wolf", "{1}{G}", 2, 2), 1);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(hand + 1, game.P0().Hand.Count);
        Assert.Equal(Zone.Battlefield, game.State.Object(wolf).Zone);
    }
}
