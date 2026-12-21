namespace MTGEngine.Tests;

public sealed class OpponentsDealtDamageTests
{
    static readonly PlayerId You = new(0);
    static readonly PlayerId Opponent = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId player)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, player, player, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, player);
        return id;
    }

    static Game Started(string name)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 20)),
            Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), handSize: 0);
        game.Emit(new StepBegan(Step.Main1, You));
        Put(game, Cards.Named(name), You);
        return game;
    }

    static void Hit(Game game, ObjectId source, PlayerId target, bool combat) =>
        game.Emit(new DamageDealt(source, TargetRef.Of(target), 2, combat));

    [Theory]
    [InlineData("Malcolm, Keen-Eyed Navigator", true)]
    [InlineData("Breeches, Brazen Plunderer", false)]
    public void SimultaneousPirateDamageCountsTheOpponentOnce(string name, bool treasure)
    {
        var game = Started(name);
        var pirate = Cards.Vanilla("Sailor", "{U}", 2, 2, "Pirate");
        var first = Put(game, pirate, You);
        var second = Put(game, pirate, You);
        var theirs = Put(game, pirate, Opponent);
        var bear = Put(game, Cards.Vanilla("Bear", "{G}", 2, 2), You);
        Hit(game, first, You, false);
        Hit(game, theirs, Opponent, false);
        Hit(game, bear, Opponent, true);
        game.CheckStateAndTriggers();
        Assert.Empty(game.State.Stack);

        var top = game.P1().Library[0];
        Hit(game, first, Opponent, false);
        Hit(game, second, Opponent, false);
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        game.ResolveStack();
        if (treasure)
            Assert.Single(game.BattlefieldOf(0), o => o.IsToken && o.Card.Subtypes.Contains("Treasure"));
        else
        {
            Assert.Equal(Zone.Exile, game.State.Object(top).Zone);
            var grant = Assert.Single(Game.Permitted(game.State, You)).Permission;
            Assert.Equal(top, grant.Card);
            Assert.True(grant.AnyMana);
            Assert.Equal(game.State.Turn, grant.ExpiresAfterTurn);
            Assert.Contains(game.LegalActions(You), a => a is PlayLand land && land.Card == top);
        }
    }

    [Fact]
    public void SkaabLootsOnceForCombatDamageOnly()
    {
        var game = Started("Hordewing Skaab");
        var zombie = Cards.Vanilla("Walker", "{B}", 2, 2, "Zombie");
        var first = Put(game, zombie, You);
        var second = Put(game, zombie, You);
        Hit(game, first, Opponent, false);
        game.CheckStateAndTriggers();
        Assert.Empty(game.State.Stack);

        var top = game.P0().Library[0];
        Hit(game, first, Opponent, true);
        Hit(game, second, Opponent, true);
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        game.ResolveStack();
        Assert.Equal(19, game.P0().Library.Count);
        Assert.Equal(Zone.Graveyard, game.State.Object(top).Zone);
    }
}
