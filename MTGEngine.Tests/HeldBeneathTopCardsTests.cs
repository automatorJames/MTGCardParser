using static MTGEngine.Tests.Held;

namespace MTGEngine.Tests;

/// <summary>"Put target nonland permanent into its owner's library just beneath the top x cards of that library": x cards above it, x the spell's X or "where x is the result" (Unexpectedly Absent, Underdark Rift).</summary>
public sealed class HeldBeneathTopCardsTests
{
    [Fact]
    public void UnexpectedlyAbsentPutsThePermanentBeneathTheTopXCards()
    {
        // "Put target nonland permanent into its owner's library just beneath the top X cards of that library."
        var game = Started(new HeldAgent(pick: OthersFirst, number: 2));
        var victim = Put(game, Bear(), 1);
        var above = game.State.Player(P1).Library.Take(2).ToList();

        Cast(game, Cards.Named("Unexpectedly Absent"));

        Assert.Equal(Zone.Library, Where(game, victim));
        Assert.Equal(2, game.State.Player(P1).Library.IndexOf(victim));
        Assert.Equal(above, game.State.Player(P1).Library.Take(2).ToList());
    }

    [Fact]
    public void UnexpectedlyAbsentWithXZeroPutsItOnTop()
    {
        var game = Started(new HeldAgent(pick: OthersFirst, number: 0));
        var victim = Put(game, Bear(), 1);

        Cast(game, Cards.Named("Unexpectedly Absent"));

        Assert.Equal(0, game.State.Player(P1).Library.IndexOf(victim));
    }

    [Fact]
    public void UnderdarkRiftPutsTheCreatureBeneathTheRolledNumberOfCards()
    {
        // "{5}, {t}, exile this land: roll a d10. Put target artifact, creature, or planeswalker into its owner's library just
        // beneath the top X cards of that library, where X is the result. Activate only as a sorcery."
        var game = Started(new HeldAgent(pick: OthersFirst));
        var rift = Put(game, Cards.Named("Underdark Rift"), 0);
        var victim = Put(game, Bear(), 1);

        Activate(game, rift, "{5}");

        Assert.Equal(Zone.Exile, Where(game, rift));
        Assert.Equal(Zone.Library, Where(game, victim));
        Assert.InRange(game.LastDieRoll, 1, 10);
        Assert.Equal(game.LastDieRoll, game.State.Player(P1).Library.IndexOf(victim));
    }
}
