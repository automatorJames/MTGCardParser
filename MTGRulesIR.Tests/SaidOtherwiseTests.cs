namespace MTGRulesIR.Tests;

/// <summary>Lines read by the words another card says the same with, and wordings read beside them.</summary>
[Collection(nameof(GrammarCollection))]
public sealed class SaidOtherwiseTests(GrammarFixture fixture)
{
    /// <summary>What a line says, all of it read.</summary>
    List<IrNode> Read(string text, string types = "Sorcery")
    {
        var nodes = fixture.Lower(text, types).Lines.SelectMany(x => x.Abilities).SelectMany(NodeWalker.Nodes).ToList();
        Assert.DoesNotContain(nodes, x => x is OpaqueAbility);
        return nodes;
    }

    /// <summary>Both wordings are read, and as the same.</summary>
    [Theory]
    [InlineData("that player loses 1 life at the beginning of their next draw step unless they pay {1} before that draw step.", "at the beginning of that player's next draw step, that player loses 1 life unless they pay {1}.")]
    [InlineData("target creature can't attack during its controller's next turn.", "during its controller's next turn, target creature can't attack.")]
    [InlineData("exile all creatures from the battlefield and all creature cards from all graveyards.", "exile all creatures. exile all creature cards from all graveyards.")]
    [InlineData("remove a loyalty counter from each of any number of permanents you control.", "choose any number of permanents you control. remove a loyalty counter from each of them.")]
    [InlineData("gain control of each permanent with a corruption counter on it.", "gain control of all permanents with corruption counters on them.")]
    [InlineData("sacrifice each other creature you control.", "sacrifice all other creatures you control.")]
    [InlineData("add two mana in any combination of {u}, {b}, and/or {r}.", "add two mana in any combination of {u}, {b}, and {r}.")]
    [InlineData("look at the top x cards of your library, where x is the number of cards in your hand, then put them back in any order.", "look at the top x cards of your library, then put them back in any order, where x is the number of cards in your hand.")]
    public void Said_the_other_way(string said, string plainly) =>
        Assert.Equal(Read(plainly).Select(x => x.GetType()), Read(said).Select(x => x.GetType()));

    [Theory]
    [InlineData("return target exiled card with flashback you own to your hand.")]
    [InlineData("put target creature card with mana value 3 exiled with this creature into its owner's graveyard.")]
    [InlineData("return target nonland permanent or suspended card to its owner's hand.")]
    public void A_target_in_exile(string text) =>
        Assert.Contains(Read(text), x => x is ObjectSelector { Quantifier: Quantifier.Target, Filter.Zone.Zone: "Exile" });

    [Theory]
    [InlineData("target player takes two extra turns after this one.")]
    [InlineData("counter all spells your opponents control and all abilities your opponents control.")]
    [InlineData("prevent all damage that would be dealt by target creature until end of turn.")]
    [InlineData("you may choose new targets for target spell or ability.")]
    [InlineData("{this} deals five times x damage to any target.")]
    public void All_of_it_is_read(string text) => Read(text);

    /// <summary>"If …" at the end of what is put off is asked then, not now.</summary>
    [Fact]
    public void An_if_at_the_later_moment()
    {
        var later = Assert.Single(Read("gain control of target creature. sacrifice it at the beginning of the next end step if it has mana value 3 or less.").OfType<Delayed>());
        Assert.IsType<Conditional>(later.Effect);
    }

    /// <summary>Only the first is the line's own: the rest is what blitz is, though the cost's sentence is folded into the first.</summary>
    [Fact]
    public void A_reminder_after_a_granted_cost_is_no_ability()
    {
        var line = Assert.Single(fixture.Lower("each creature spell you cast has blitz. the blitz cost is equal to its mana cost. (you may choose to cast that spell for its blitz cost. if you do, it gains haste and \"when this creature dies, draw a card.\" sacrifice it at the beginning of the next end step.)").Lines);
        Assert.Equal(Enumerable.Range(1, line.Abilities.Count - 1), line.Reminders);
    }
}
