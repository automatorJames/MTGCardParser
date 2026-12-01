using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The sixty-eighth engine round: bargain and exploit.</summary>
public sealed class EngineRoundSixtyEightTests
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

    static Game Started(string land, IDecisionMaker second = null, int lands = 4)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic(land), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), second ?? new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        for (var i = 0; i < lands; i++)
            Put(game, Cards.Basic(land), 0);
        return game;
    }

    [Fact]
    public void BargainingSacrificesAnArtifactAndChangesTheSpell()
    {
        // Back for Seconds: "return up to two target creature cards from your graveyard to your hand. If this spell was bargained, you may put one of those cards with mana value 4 or less onto the battlefield instead."
        var game = Started("Swamp");
        var torch = Put(game, Cards.Named("Blazing Torch"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0, Zone.Graveyard);
        var ogre = Put(game, Cards.Vanilla("Ogre", "{2}{R}", 3, 3), 0, Zone.Graveyard);
        var seconds = Put(game, Cards.Named("Back for Seconds"), 0, Zone.Hand);

        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == seconds), new PlayerId(0));
        game.ResolveStack();
        Assert.Contains(game.Log, x => x is CastOptionsChosen { Options: var options } && options.Contains("Bargained"));
        Assert.Equal(Zone.Graveyard, game.State.Object(torch).Zone);
        Assert.Single(new[] { bear, ogre }, id => game.State.Object(id).Zone == Zone.Battlefield);
        Assert.Single(new[] { bear, ogre }, id => game.State.Object(id).Zone == Zone.Hand);
    }

    [Fact]
    public void ExploitingACreatureSetsOffTheExploitTrigger()
    {
        // Silumgar Butcher: exploit; "when this creature exploits a creature, target creature gets -3/-3 until end of turn."
        var game = Started("Swamp", lands: 5);
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var ogre = Put(game, Cards.Vanilla("Ogre", "{2}{R}", 3, 3), 1);
        var butcher = Put(game, Cards.Named("Silumgar Butcher"), 0, Zone.Hand);

        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == butcher), new PlayerId(0));
        game.ResolveStack();
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
        game.ResolveStack();
        var exploit = Assert.Single(game.Log.OfType<KeywordActionTaken>(), x => x.Keyword == "Exploit");
        Assert.Equal(butcher, exploit.Object);
        Assert.NotNull(exploit.Other);
        Assert.Equal(Zone.Graveyard, game.State.Object(exploit.Other.Value).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(ogre).Zone);
    }
}
