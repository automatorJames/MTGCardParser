namespace MTGRulesIR.Tests;

/// <summary>Conditions: on what an effect just did, on what has happened in the turn, and on how things stand.</summary>
[Collection(nameof(GrammarCollection))]
public sealed class ConditionWordingTests(GrammarFixture fixture)
{
    T Asked<T>(string condition) where T : Condition =>
        Assert.IsType<T>(Assert.Single(NodeWalker.Nodes(fixture.LowerAbility(condition + ", you draw a card.", "Sorcery")).OfType<Conditional>()).If);

    [Theory]
    [InlineData("if it entered from your graveyard or you cast it from your graveyard", "EntersFromYourGraveyard", true)]
    [InlineData("if one or more of them entered from exile or was cast from exile", "EntersFromExile", false)]
    [InlineData("if they entered or were cast from a graveyard", "EntersFromAGraveyard", false)]
    public void Entered_or_cast(string text, string entered, bool byYou)
    {
        var either = Asked<Or>(text);
        Assert.Equal([entered], Assert.IsType<ObjectEvent>(Assert.IsType<Happened>(either.Conditions[0]).Event).Events);
        Assert.Equal(byYou, Assert.IsType<WasCast>(either.Conditions[1]).By is not null);
    }

    [Theory]
    [InlineData("if eight or more cards were returned to your hand this way", "ReturnedThisWay", Comparison.GreaterOrEqual)]
    [InlineData("if no creature cards were revealed this way", "RevealedThisWay", Comparison.Equal)]
    public void Counted_this_way(string text, string what, Comparison comparison)
    {
        var counted = Asked<CompareCount>(text);
        Assert.Equal(comparison, counted.Comparison);
        Assert.Contains(Assert.IsType<ObjectSelector>(Assert.IsType<CountOf>(counted.Count).Of).Filter.Qualifiers, x => x.Quality == what);
    }

    [Theory]
    [InlineData("if a permanent you controlled or a token was destroyed this way", "Destroyed", 2)]
    [InlineData("if an instant card or a card with flash is exiled this way", "Exiled", 2)]
    [InlineData("if a permanent's ability is countered this way", "Countered", 1)]
    [InlineData("if a card named {this} was revealed this way", "Revealed", 1)]
    public void Affected_this_way(string text, string action, int asked)
    {
        var affected = NodeWalker.Nodes(fixture.LowerAbility(text + ", you draw a card.", "Sorcery")).OfType<WasAffectedThisWay>().ToList();
        Assert.Equal(asked, affected.Count);
        Assert.All(affected, x => Assert.Equal(action, x.Action));
    }

    [Theory]
    [InlineData("if it was the second spell you cast this turn", 1)]
    [InlineData("if it's the second creature spell you cast this turn", 2)]
    public void Which_spell_it_was(string text, int qualifiers)
    {
        var kind = Asked<IsKind>(text);
        Assert.Equal("Second", kind.Qualified.Qualifiers[0].Quality);
        Assert.Equal(qualifiers, kind.Qualified.Qualifiers.Count);
    }

    [Fact]
    public void One_characteristic_against_another()
    {
        var compared = Asked<CompareCount>("if that creature's power is greater than this creature's");
        Assert.Equal((Comparison.Greater, "Power"), (compared.Comparison, Assert.IsType<CharacteristicOf>(compared.Threshold).Characteristic));
    }

    [Fact]
    public void Do_or_if() => Assert.IsType<OutcomeCondition>(Asked<Or>("if you do or if you control a dragon").Conditions[0]);

    [Fact]
    public void No_colored_mana() => Assert.Equal(("Colored", true), Asked<ManaSpent>("if no colored mana was spent to cast it") is var spent ? (spent.Color, spent.Exactly) : default);

    [Fact]
    public void A_condition_before_what_a_spell_costs()
    {
        var changed = Assert.IsType<CostModification>(Assert.IsType<StaticAbility>(fixture.LowerAbility("if you have 3 or less life, this spell costs {6} less to cast.", "Creature")).Effect);
        Assert.IsType<CompareCount>(changed.Condition);
    }

    /// <summary>What was done under the trigger's condition is what "if you do" asks about.</summary>
    [Fact]
    public void If_you_do_under_the_condition()
    {
        var trigger = Assert.IsType<TriggeredAbility>(fixture.LowerAbility("when this creature enters, if you control a dragon, sacrifice this creature. if you do, draw a card.", "Creature"));
        Assert.NotNull(trigger.If);
        Assert.IsType<Sequence>(Assert.IsType<Conditional>(trigger.Effect).Then);
    }

    [Fact]
    public void It_in_a_standing_rule_is_this() =>
        Assert.All(NodeWalker.Nodes(fixture.LowerAbility("as long as there are three or more cards exiled with this creature, it gets +3/+3.", "Creature")).OfType<Pump>(), x => Assert.IsType<Self>(x.Objects));
}
