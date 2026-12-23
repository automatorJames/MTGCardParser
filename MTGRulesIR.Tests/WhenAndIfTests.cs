namespace MTGRulesIR.Tests;

/// <summary>Conditions on what the step before did or on how things stand, and what an effect sets up for later in the turn.</summary>
[Collection(nameof(GrammarCollection))]
public sealed class WhenAndIfTests(GrammarFixture fixture)
{
    List<IrNode> Read(string text) => NodeWalker.Nodes(fixture.LowerAbility(text, "Creature")).ToList();

    Condition If(string condition) => Assert.Single(Read("if " + condition + ", you draw a card.").OfType<Conditional>()).If;

    [Theory]
    [InlineData("the discarded card was multicolored", "Multicolored")]
    [InlineData("the discarded card was red", "Red")]
    public void What_a_card_was(string condition, string aspect) =>
        Assert.Equal(aspect, Assert.Single(Assert.IsType<ObjectIs>(If(condition)).Aspects).Value);

    [Fact]
    public void Its_power_as_it_was_sacrificed()
    {
        var compared = Assert.IsType<CompareCount>(If("the sacrificed creature had power 3 or greater"));
        Assert.Equal("Power", Assert.IsType<CharacteristicOf>(compared.Count).Characteristic);
    }

    /// <summary>A trigger on "this way" is what was done here, and not every time it is done.</summary>
    [Fact]
    public void When_you_discard_this_way()
    {
        var read = Read("{2}: draw a card, then discard a card. when you discard a card this way, put a +1/+1 counter on this creature.");
        Assert.IsType<WasAffectedThisWay>(Assert.Single(read.OfType<WhenDone>()).If);
        Assert.Empty(read.OfType<TriggeredAbility>());
    }

    /// <summary>"Whenever you attack this turn" as an effect: set up for the turn, not an ability of the card.</summary>
    [Fact]
    public void Whenever_you_attack_this_turn()
    {
        var read = Read("{2}{w}, {t}: whenever you attack this turn, create two 1/1 red warrior creature tokens that are tapped and attacking.");
        Assert.IsType<Delayed>(Assert.Single(read.OfType<Lasting>()).Effect);
        Assert.Empty(read.OfType<TriggeredAbility>());
    }

    [Fact]
    public void When_this_dies_this_turn()
    {
        var read = Read("{2}: this creature fights another target creature you control. when this creature dies this turn, return it to the battlefield transformed under your control.");
        Assert.Single(read.OfType<Delayed>());
        Assert.Empty(read.OfType<TriggeredAbility>());
    }

    /// <summary>The trigger holds both actions, and "of it" doesn't take the second out of it.</summary>
    [Fact]
    public void Two_actions_of_one_trigger()
    {
        var trigger = Assert.IsType<TriggeredAbility>(fixture.LowerAbility("when this creature dies, return it to the battlefield under its owner's control at the beginning of the next end step and you skip your next draw step.", "Creature"));
        Assert.Contains(NodeWalker.Nodes(trigger.Effect), x => x is Skip);
    }

    [Fact]
    public void As_much_as_was_removed()
    {
        var read = Read("exile each nonland permanent with mana value less than or equal to the number of counters removed this way.");
        Assert.Equal("CountersRemoved", Assert.Single(read.OfType<AmountThisWay>()).Kind);
    }
}
