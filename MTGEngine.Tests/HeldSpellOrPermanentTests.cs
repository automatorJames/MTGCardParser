using static MTGEngine.Tests.Held;

namespace MTGEngine.Tests;

/// <summary>"Return target spell or nonland permanent an opponent controls to its owner's hand": the qualifier and the controller narrow both the spell and the permanent (Sink into Stupor).</summary>
public sealed class HeldSpellOrPermanentTests
{
    static CardDefinition Stupor => Cards.Named("Sink into Stupor // Soporific Springs");

    [Fact]
    public void SinkIntoStuporBouncesAnOpponentsNonlandPermanent()
    {
        var game = Started(new HeldAgent(pick: OthersFirst));
        var bear = Put(game, Bear(), 1);

        Cast(game, Stupor);

        Assert.Equal(Zone.Hand, Where(game, bear));
    }

    [Fact]
    public void SinkIntoStuporCantTargetLandsOrYourOwnPermanents()
    {
        var game = Started();
        Put(game, Cards.Basic("Plains"), 1);
        Put(game, Bear(), 0);
        Flush(game);
        var spell = Put(game, Stupor, 0, Zone.Hand);

        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == spell);
    }

    [Fact]
    public void SinkIntoStuporReturnsAnOpponentsSpell()
    {
        var game = Started();
        var mine = Put(game, Bear("My Bear"), 0);
        game.Emit(new StepBegan(Step.Main1, P1));
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(P1, color, 4));
        var theirs = Put(game, new CardDefinition("Quick Thought", ManaCost.Parse("{U}"), [], ["Instant"], [], null, null, null, [], [], []), 1, Zone.Hand);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == theirs), P1);
        Assert.Equal(Zone.Stack, Where(game, theirs));

        game.Emit(new StepBegan(Step.Main1, P0));
        Flush(game);
        var stupor = Put(game, Stupor, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == stupor), P0);
        Settle(game);

        Assert.Equal(Zone.Hand, Where(game, theirs));
        Assert.Equal(Zone.Battlefield, Where(game, mine));
    }
}
