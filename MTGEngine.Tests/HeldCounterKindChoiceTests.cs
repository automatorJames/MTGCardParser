using static MTGEngine.Tests.Held;

namespace MTGEngine.Tests;

/// <summary>"Put your choice of a reach, menace, trample, or haste counter on target dinosaur": one counter, its kind chosen from kinds named once before "counter" (Owen Grady, T-45 Power Armor, The Night of the Doctor, Assaultron Dominator).</summary>
public sealed class HeldCounterKindChoiceTests
{
    [Theory]
    [InlineData(0, "reach")]
    [InlineData(2, "trample")]
    [InlineData(3, "haste")]
    public void OwenGradyPutsTheChosenKeywordCounterOnADinosaur(int pick, string kind)
    {
        // "{t}: put your choice of a reach, menace, trample, or haste counter on target dinosaur. activate only as a sorcery."
        var game = Started(new HeldAgent(one: _ => pick));
        var owen = Put(game, Cards.Named("Owen Grady, Raptor Trainer"), 0);
        var raptor = Put(game, Creature("Raptor", "Dinosaur"), 0);

        Activate(game, owen);

        var counters = new[] { "reach", "menace", "trample", "haste" };
        Assert.Equal(1, game.State.Object(raptor).CountersOf(kind));
        Assert.Equal(1, counters.Sum(x => game.State.Object(raptor).CountersOf(x)));
    }

    [Fact]
    public void OwenGradyNeedsADinosaurToTarget()
    {
        var game = Started();
        var owen = Put(game, Cards.Named("Owen Grady, Raptor Trainer"), 0);
        Put(game, Bear(), 0);
        Flush(game);
        Assert.False(CanActivate(game, owen));
    }

    [Fact]
    public void TheNightOfTheDoctorsSecondChapterGivesTheReturnedCreatureTheChosenCounter()
    {
        // "ii — return target legendary creature card from your graveyard to the battlefield. put your choice of a first strike,
        // vigilance, or lifelink counter on it."
        var game = Started(new HeldAgent(one: _ => 2));
        var legend = Put(game, new CardDefinition("Old Hero", ManaCost.Parse("{2}{W}"), ["Legendary"], ["Creature"], ["Human"], 3, 3, null, [], [], []), 0, Zone.Graveyard);
        var saga = Cast(game, Cards.Named("The Night of the Doctor"));
        Assert.Equal(Zone.Battlefield, Where(game, saga));

        game.Emit(new CountersChanged(saga, "lore", 1));
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, legend));
        Assert.Equal(1, game.State.Object(legend).CountersOf("lifelink"));
        Assert.Equal(0, game.State.Object(legend).CountersOf("first strike") + game.State.Object(legend).CountersOf("vigilance"));
    }
}
