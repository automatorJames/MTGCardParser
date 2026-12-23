namespace MTGRulesIR.Tests;

/// <summary>Sentences that say two things of one, read with each and joined where the two readings differ.</summary>
[Collection(nameof(GrammarCollection))]
public sealed class JoinedThingsTests(GrammarFixture fixture)
{
    static T Only<T>(IrNode node) where T : IrNode => Assert.Single(MTGRulesIR.Lowering.NodeWalker.Nodes(node).OfType<T>());

    [Theory]
    [InlineData("{1}, discard a land card or shrine card: draw a card.", "Land", "Shrine")]
    [InlineData("{1}, discard a mountain card or a red card: draw a card.", "Mountain", "Red")]
    public void One_group_with_either_quality(string text, string one, string other)
    {
        var choice = Only<QualifierChoice>(fixture.LowerAbility(text, "Artifact"));
        Assert.Equal((one, other, Connective.Or), (choice.Options[0].Quality, choice.Options[1].Quality, choice.Conjunction));
    }

    /// <summary>What stands before the first isn't left standing before the second: "white creatures", not "green white creatures".</summary>
    [Fact]
    public void Two_groups()
    {
        var both = Only<Union>(fixture.LowerAbility("green creatures and white creatures have protection from gorgons.", "Creature"));
        Assert.Equal(["Green", "White"], both.Members.Select(x => Assert.Single(Assert.IsType<ObjectSelector>(x).Filter.Qualifiers).Quality));
    }

    /// <summary>Both spells, though "a creature or an artifact" would be one of a group.</summary>
    [Fact]
    public void Both_conditions() =>
        Assert.Equal(2, Only<And>(fixture.LowerAbility("if you've cast a spell named peer through depths and a spell named reach through mists this turn, draw a card.", "Instant")).Conditions.Count);

    [Fact]
    public void Neither_of_two_things_happened() =>
        Assert.Equal(2, Only<Or>(Only<Not>(fixture.LowerAbility("this creature can't be the target of spells unless it attacked or blocked this turn.", "Creature"))).Conditions.Count);

    /// <summary>Each amount keeps its own condition.</summary>
    [Fact]
    public void Two_amounts_with_a_condition_each() =>
        Assert.Equal(2, fixture.Lower("this spell costs {1} less to cast if you control an artifact and {1} less to cast if you control an enchantment.", "Sorcery").Lines.SelectMany(x => x.Abilities).SelectMany(x => MTGRulesIR.Lowering.NodeWalker.Nodes(x)).OfType<CostModification>().Count());

    [Theory]
    [InlineData("{this} deals 2 damage to each attacking creature or {this} deals 2 damage to each blocking creature.")]
    [InlineData("you may discard a card or sacrifice a land.")]
    public void One_thing_done_or_the_other(string text) => Assert.Equal(2, Only<ChoiceOf>(fixture.LowerAbility(text, "Sorcery")).Options.Count);

    /// <summary>"X … and/or cards from their hand" are X in all, which two groups of X aren't: the line isn't read.</summary>
    [Fact]
    public void So_many_of_two_groups_together() =>
        Assert.NotEmpty(MTGRulesIR.Lowering.OpaqueNodes.In(fixture.LowerAbility("each player exiles two permanents they control and/or cards from their hand.", "Sorcery")));

    [Theory]
    [InlineData("destroy each creature without a hunger counter on it.")]
    [InlineData("destroy each creature with no hunger counters on it.")]
    public void Without_a_counter(string text) =>
        Assert.Equal(("hunger", new Fixed(0)), (Only<WithCounters>(fixture.LowerAbility(text, "Sorcery")).Counters.Kind, Only<WithCounters>(fixture.LowerAbility(text, "Sorcery")).Counters.Count));

    /// <summary>"Choose A or B. Creatures you control gain that ability" is to gain one's choice of them.</summary>
    [Fact]
    public void The_chosen_ability() =>
        Assert.Equal(fixture.LowerAbility("creatures you control gain your choice of first strike, vigilance, or lifelink until end of turn.", "Sorcery").ToString(),
            fixture.LowerAbility("choose first strike, vigilance, or lifelink. creatures you control gain that ability until end of turn.", "Sorcery").ToString());

    /// <summary>A condition straight after the trigger is all of what follows' and the trigger's too (603.4); one said last is asked only as the ability resolves.</summary>
    [Fact]
    public void A_condition_after_the_trigger()
    {
        var swashbuckler = Assert.IsType<TriggeredAbility>(fixture.LowerAbility("whenever you attack, if a pirate and a vehicle attacked this combat, draw three cards, then discard two cards.", "Creature"));
        Assert.Equal(2, Assert.IsType<And>(swashbuckler.If).Conditions.Count);
        Assert.Equal(2, Assert.IsType<Sequence>(swashbuckler.Effect).Steps.Count);
        var reaper = Assert.IsType<TriggeredAbility>(fixture.LowerAbility("at the beginning of your end step, put a +1/+1 counter on this creature if a permanent was put into a graveyard from the battlefield this turn.", "Creature"));
        Assert.Null(reaper.If);
        Assert.True(Assert.IsType<Conditional>(reaper.Effect).Closing);
    }

    /// <summary>What stands in parentheses explains, whatever the grammar knows of it.</summary>
    [Fact]
    public void What_only_explains() =>
        Assert.Equal(fixture.LowerAbility("flash", "Creature").ToString(), fixture.LowerAbility("flash (you may cast this card any time you could cast an instant.)", "Creature").ToString());

    /// <summary>What both begin with is done once: "look at the top four cards …, then put up to two of them back … and the rest into your graveyard".</summary>
    [Fact]
    public void What_both_begin_with() =>
        Only<LookAt>(fixture.LowerAbility("if this spell was bargained, look at the top four cards of your library, then put up to two of them back on top of your library in any order and the rest into your graveyard.", "Sorcery"));
}
