using static MTGEngine.Tests.Held;

namespace MTGEngine.Tests;

/// <summary>"Exile each creature with power greater than the number of cards in your hand": a characteristic bounded strictly by a count, without "or equal to" (Nightmare Unmaking).</summary>
public sealed class HeldStrictBoundTests
{
    [Theory]
    [InlineData(0, false, true)]
    [InlineData(1, true, false)]
    public void NightmareUnmakingExilesOnlyStrictlyGreaterOrLesserPower(int mode, bool cubGone, bool giantGone)
    {
        // "Choose one — • Exile each creature with power greater than the number of cards in your hand. • Exile each creature
        // with power less than the number of cards in your hand."
        var game = Started(new HeldAgent(one: chosen => chosen.Prompt.StartsWith("Choose a mode", StringComparison.Ordinal) ? mode : 0));
        Put(game, Cards.Basic("Forest"), 0, Zone.Hand);
        Put(game, Cards.Basic("Forest"), 0, Zone.Hand);
        var cub = Put(game, Cards.Vanilla("Cub", "{G}", 1, 1), 1);
        var bear = Put(game, Bear(), 1);
        var giant = Put(game, Cards.Vanilla("Giant", "{4}{G}", 3, 3), 1);

        // Two cards in hand once the spell is on the stack: the bear's power 2 is neither greater nor less.
        Cast(game, Cards.Named("Nightmare Unmaking"));

        Assert.Equal(cubGone ? Zone.Exile : Zone.Battlefield, Where(game, cub));
        Assert.Equal(Zone.Battlefield, Where(game, bear));
        Assert.Equal(giantGone ? Zone.Exile : Zone.Battlefield, Where(game, giant));
    }
}
