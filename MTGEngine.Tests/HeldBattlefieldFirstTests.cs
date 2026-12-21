using static MTGEngine.Tests.Held;

namespace MTGEngine.Tests;

/// <summary>"Put onto the battlefield under your control all creature cards in all graveyards that were put there from the battlefield this turn": the destination first, the cards a long phrase (Thrilling Encore, Myojin of Grim Betrayal).</summary>
public sealed class HeldBattlefieldFirstTests
{
    [Fact]
    public void ThrillingEncoreTakesTheCreaturesThatDiedThisTurnOnly()
    {
        // "Put onto the battlefield under your control all creature cards in all graveyards that were put there from the
        // battlefield this turn."
        var game = Started();
        var died = Put(game, Bear("Dead Bear"), 1);
        game.MoveToZone(died, Zone.Graveyard);
        var discarded = Put(game, Bear("Discarded Bear"), 1, Zone.Graveyard);
        var mine = Put(game, Bear("My Bear"), 0);
        game.MoveToZone(mine, Zone.Graveyard);
        Settle(game);

        Cast(game, Cards.Named("Thrilling Encore"));

        Assert.Equal(Zone.Battlefield, Where(game, died));
        Assert.Equal(P0, game.State.Object(died).Controller);
        Assert.Equal(Zone.Battlefield, Where(game, mine));
        Assert.Equal(Zone.Graveyard, Where(game, discarded));
    }

    [Fact]
    public void MyojinOfGrimBetrayalTakesCreatureCardsPutIntoGraveyardsFromAnywhere()
    {
        // "Remove an indestructible counter from {this}: put onto the battlefield under your control all creature cards in all
        // graveyards that were put there from anywhere this turn."
        var game = Started();
        var myojin = Put(game, Cards.Named("Myojin of Grim Betrayal"), 0);
        game.Emit(new CountersChanged(myojin, "indestructible", 1));
        var died = Put(game, Bear("Dead Bear"), 1);
        game.MoveToZone(died, Zone.Graveyard);
        var discarded = Put(game, Bear("Discarded Bear"), 1, Zone.Graveyard);
        Settle(game);

        Activate(game, myojin);

        Assert.Equal(0, game.State.Object(myojin).CountersOf("indestructible"));
        Assert.Equal(Zone.Battlefield, Where(game, died));
        Assert.Equal(Zone.Battlefield, Where(game, discarded));
        Assert.Equal(P0, game.State.Object(discarded).Controller);
    }
}
