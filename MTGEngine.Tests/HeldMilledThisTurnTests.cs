using static MTGEngine.Tests.Held;

namespace MTGEngine.Tests;

/// <summary>"Target land card in a graveyard that was milled this turn": milled this turn and in the graveyard since (Tato Farmer).</summary>
public sealed class HeldMilledThisTurnTests
{
    /// <summary>The top card of <paramref name="player"/>'s library milled, as the mill effect does it.</summary>
    static ObjectId Mill(Game game, PlayerId player)
    {
        var top = game.State.Player(player).Library[0];
        game.Emit(new Milled(player, top));
        game.MoveToZone(top, Zone.Graveyard);
        return top;
    }

    [Fact]
    public void TatoFarmerPutsAMilledLandOntoTheBattlefieldTappedUnderYourControl()
    {
        // "{t}: put target land card in a graveyard that was milled this turn onto the battlefield tapped under your control."
        var game = Started();
        var farmer = Put(game, Cards.Named("Tato Farmer"), 0);
        var milled = Mill(game, P1);

        Activate(game, farmer);

        Assert.Equal(Zone.Battlefield, Where(game, milled));
        Assert.Equal(P0, game.State.Object(milled).Controller);
        Assert.True(game.State.Object(milled).Tapped);
    }

    [Fact]
    public void TatoFarmerCantTakeALandThatWasntMilled()
    {
        var game = Started();
        var farmer = Put(game, Cards.Named("Tato Farmer"), 0);
        Put(game, Cards.Basic("Plains"), 1, Zone.Graveyard);
        Flush(game);

        Assert.False(CanActivate(game, farmer));
    }

    [Fact]
    public void ALandMilledAndReturnedToTheGraveyardIsNoLongerTheMilledCard()
    {
        var game = Started();
        var farmer = Put(game, Cards.Named("Tato Farmer"), 0);
        var milled = Mill(game, P1);
        game.MoveToZone(milled, Zone.Hand);
        game.MoveToZone(milled, Zone.Graveyard);
        Flush(game);

        Assert.False(CanActivate(game, farmer));
    }
}
