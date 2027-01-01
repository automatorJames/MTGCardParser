using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The thirty-sixth engine round: zone replacements with more to them: shuffling into the library, exiling with a token or life, an optional move to the top of the library, granted to others.</summary>
public sealed class EngineRoundThirtySixTests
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
        GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 20)), Cards.DeckOf("B", (Cards.Basic("Forest"), 20)), new GreedyAgent(attacks: false), new GreedyAgent(attacks: false), 0);

    [Fact]
    public void BlightsteelColossusShufflesIntoItsLibraryInsteadOfDying()
    {
        var game = Started();
        var colossus = Put(game, Cards.Named("Blightsteel Colossus"), 0);
        var library = game.P0().Library.Count;

        // Indestructible, so it's sacrificed rather than destroyed.
        game.MoveToZone(colossus, Zone.Graveyard);

        Assert.Equal(Zone.Library, game.State.Object(colossus).Zone);
        Assert.Equal(library + 1, game.P0().Library.Count);
        Assert.Contains(game.Log, x => x is LibraryShuffled shuffled && shuffled.Player == new PlayerId(0));
    }

    [Fact]
    public void KalitasExilesOpponentsDyingCreaturesAndMakesZombies()
    {
        var game = Started();
        Put(game, Cards.Named("Kalitas, Traitor of Ghet"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        var mine = Put(game, Cards.Vanilla("Knight", "{1}{W}", 2, 2), 0);

        game.Destroy(bear);
        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
        var zombie = Assert.Single(game.BattlefieldOf(0), x => x.Card.IsToken);
        Assert.Contains("Zombie", zombie.Card.Subtypes);

        // Your own creatures die as usual.
        game.Destroy(mine);
        Assert.Equal(Zone.Graveyard, game.State.Object(mine).Zone);
    }

    [Fact]
    public void HeadOfTheHuntMakesAWolfWhenItExiles()
    {
        var game = Started();
        Put(game, Cards.Named("Head of the Hunt"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);

        game.Destroy(bear);

        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
        // "When you do, create a 2/2 green Wolf creature token": a trigger of its own (603.12).
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Contains("Wolf", Assert.Single(game.BattlefieldOf(0), x => x.Card.IsToken).Card.Subtypes);
    }

    [Fact]
    public void TheDarknessCrystalExilesAndGainsLife()
    {
        var game = Started();
        Put(game, Cards.Named("The Darkness Crystal"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);

        game.Destroy(bear);

        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
        Assert.Equal(22, game.P0().Life);
    }

    [Fact]
    public void PulmonicSliverLetsSliversGoOnTopOfTheLibraryInstead()
    {
        var game = Started();
        Put(game, Cards.Named("Pulmonic Sliver"), 0);
        var muscle = Put(game, Cards.Named("Muscle Sliver"), 0);

        // The greedy controller says yes.
        game.Destroy(muscle);

        Assert.Equal(Zone.Library, game.State.Object(muscle).Zone);
        Assert.Equal(muscle, game.P0().Library[0]);
    }
}
