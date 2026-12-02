using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The ninety-sixth engine round: the highest life total, permanents put onto the battlefield as an event, every basic land type, unattaching as a cost, casting from a zone.</summary>
public sealed class EngineRoundNinetySixTests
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
    public void LifeTotalsBecomeTheHighestAmongPlayers()
    {
        // Arbiter of Knollridge: "when this creature enters, each player's life total becomes the highest life total among all players."
        var game = Started("Plains");
        game.Emit(new LifeChanged(new PlayerId(0), -7, "test"));
        Put(game, Cards.Named("Arbiter of Knollridge"), 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(20, game.P0().Life);
        Assert.Equal(20, game.P1().Life);
    }

    [Fact]
    public void APlayerPuttingACreatureOntoTheBattlefieldTriggersAgainstThatPlayer()
    {
        // Overburden: "whenever a player puts a nontoken creature onto the battlefield, that player returns a land they control to its owner's hand."
        var game = Started("Island");
        Put(game, Cards.Named("Overburden"), 0);
        var theirLand = Put(game, Cards.Basic("Plains"), 1);
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(Zone.Hand, game.State.Object(theirLand).Zone);
        Assert.Equal(4, game.BattlefieldOf(0).Count(x => x.Card.IsLand));
    }

    [Fact]
    public void EveryBasicLandTypeIsEveryBasicLandType()
    {
        // Prismatic Omen: "lands you control are every basic land type in addition to their other types."
        var game = Started("Plains", 1);
        Put(game, Cards.Named("Prismatic Omen"), 0);
        var plains = Assert.Single(game.BattlefieldOf(0), x => x.Card.IsLand);
        var types = Characteristics.Of(game.State, plains).Subtypes;
        Assert.All(new[] { "Plains", "Island", "Swamp", "Mountain", "Forest" }, t => Assert.Contains(t, types));
    }
}
