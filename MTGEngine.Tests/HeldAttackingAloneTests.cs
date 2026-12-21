using static MTGEngine.Tests.Held;

namespace MTGEngine.Tests;

/// <summary>"Target creature that's attacking alone": the only attacking creature (Viper, Cruel Conspirator).</summary>
public sealed class HeldAttackingAloneTests
{
    [Fact]
    public void ViperPumpsACreatureAttackingAlone()
    {
        // "{b}: target creature that's attacking alone gets +1/+1 until end of turn."
        var game = Started();
        var viper = Put(game, Cards.Named("Viper, Cruel Conspirator"), 0);
        var bear = Put(game, Bear(), 0);
        game.Emit(new AttackersDeclared(P0, [bear]));

        Activate(game, viper);

        Assert.Equal(3, Characteristics.Of(game.State, game.State.Object(bear)).Power);
    }

    [Fact]
    public void ViperHasNoTargetWhenTwoCreaturesAttack()
    {
        var game = Started();
        var viper = Put(game, Cards.Named("Viper, Cruel Conspirator"), 0);
        var bear = Put(game, Bear(), 0);
        var other = Put(game, Bear("Other Bear"), 0);
        game.Emit(new AttackersDeclared(P0, [bear, other]));
        Flush(game);

        Assert.False(CanActivate(game, viper));
    }
}
