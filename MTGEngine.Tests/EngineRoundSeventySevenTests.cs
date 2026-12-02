using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The seventy-seventh engine round: a permanent's "when …, X, then Y" line as one triggered ability.</summary>
public sealed class EngineRoundSeventySevenTests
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
    public void WheneverYouAttackDrawThenDiscardIsOneTrigger()
    {
        // Boosted Sloop: "whenever you attack, draw a card, then discard a card."
        var game = Started("Island");
        Put(game, Cards.Named("Boosted Sloop"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var hand = game.P0().Hand.Count;
        var before = game.Log.Count;

        game.Emit(new AttackersDeclared(new PlayerId(0), [bear]));
        game.CheckStateAndTriggers();
        game.ResolveStack();

        Assert.Contains(game.Log.Skip(before), x => x is Drew { Player.Value: 0 });
        Assert.Contains(game.Log.Skip(before), x => x is Discarded { Player.Value: 0 });
        Assert.Equal(hand, game.P0().Hand.Count);
    }

    [Fact]
    public void WhenYouSacrificeThisAuraSearchesAndPlacesWhatItFound()
    {
        // Ordeal of Nylea: "when you sacrifice this aura, search your library for up to two basic land cards, put them onto the battlefield tapped, then shuffle."
        var game = Started("Forest");
        var ordeal = Put(game, Cards.Named("Ordeal of Nylea"), 0);
        var lands = game.BattlefieldOf(0).Count(x => x.Card.IsLand);

        Assert.True(game.Sacrifice(new PlayerId(0), ordeal));
        game.CheckStateAndTriggers();
        game.ResolveStack();

        Assert.Equal(Zone.Graveyard, game.State.Object(ordeal).Zone);
        Assert.Equal(lands + 2, game.BattlefieldOf(0).Count(x => x.Card.IsLand));
        Assert.Equal(2, game.BattlefieldOf(0).Count(x => x.Card.IsLand && x.Tapped));
    }

    [Fact]
    public void WhenYouSacrificeThisCreatureEachOpponentDiscardsYouDrawAndGainLife()
    {
        // Daemogoth Woe-Eater: "when you sacrifice this creature, each opponent discards a card, you draw a card, and you gain 2 life."
        var game = Started("Swamp");
        var demon = Put(game, Cards.Named("Daemogoth Woe-Eater"), 0);
        Put(game, Cards.Basic("Plains"), 1, Zone.Hand);
        Put(game, Cards.Basic("Plains"), 1, Zone.Hand);
        var mine = game.P0().Hand.Count;
        var theirs = game.P1().Hand.Count;
        var life = game.P0().Life;

        Assert.True(game.Sacrifice(new PlayerId(0), demon));
        game.CheckStateAndTriggers();
        game.ResolveStack();

        Assert.Equal(theirs - 1, game.P1().Hand.Count);
        Assert.Equal(mine + 1, game.P0().Hand.Count);
        Assert.Equal(life + 2, game.P0().Life);
    }
}
