using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The seventy-fifth engine round: abilities that trigger an additional time.</summary>
public sealed class EngineRoundSeventyFiveTests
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
    public void PanharmoniconDoublesAnEntersTrigger()
    {
        // Elvish Visionary: "when this creature enters, draw a card." With Panharmonicon, twice.
        var game = Started("Forest");
        Put(game, Cards.Named("Panharmonicon"), 0);
        var hand = game.P0().Hand.Count;
        Put(game, Cards.Named("Elvish Visionary"), 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(hand + 2, game.P0().Hand.Count);
    }

    [Fact]
    public void TeysaDoublesADiesTriggerButNotAnEntersTrigger()
    {
        // Doomed Dissenter: "when this creature dies, create a 2/2 black zombie creature token." Teysa Karlov doubles dying triggers only.
        var game = Started("Swamp");
        Put(game, Cards.Named("Teysa Karlov"), 0);
        var hand = game.P0().Hand.Count;
        Put(game, Cards.Named("Elvish Visionary"), 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(hand + 1, game.P0().Hand.Count);

        var dissenter = Put(game, Cards.Named("Doomed Dissenter"), 0);
        game.MoveToZone(dissenter, Zone.Graveyard, new PlayerId(0));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(2, game.BattlefieldOf(0).Count(x => x.IsToken && x.Card.Subtypes.Contains("Zombie")));
    }
}
