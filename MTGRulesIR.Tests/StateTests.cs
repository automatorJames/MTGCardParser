namespace MTGRulesIR.Tests;

/// <summary>How things are with an object (Rules.States), what an earlier step did, counted (Rules.ThisWay), and a bound on what is paid (BoundedPayment).</summary>
[Collection(nameof(GrammarCollection))]
public sealed class StateTests(GrammarFixture fixture)
{
    T One<T>(string text, string types = "Creature") where T : class => Assert.Single(NodeWalker.Nodes(fixture.LowerAbility(text, types)).OfType<T>());

    /// <summary>"Differently named lands": the names are counted, not the lands.</summary>
    [Fact]
    public void Differently_named_counts_names() =>
        Assert.Equal("Name", One<DistinctCount>("you gain life equal to the number of differently named lands you control.", "Sorcery").Aspect);

    [Theory]
    [InlineData("draw a card if its mana value is odd.", Comparison.Odd)]
    [InlineData("draw a card if its power is exactly 20.", Comparison.Equal)]
    [InlineData("draw a card if her power is 4 or greater.", Comparison.GreaterOrEqual)]
    public void What_a_characteristic_is(string text, Comparison comparison) =>
        Assert.Equal(comparison, One<CompareCount>(text, "Sorcery").Comparison);

    [Fact]
    public void Attacking_you() =>
        Assert.Equal("Attacking", One<InCombatWith>("this spell costs {2} less to cast if a creature is attacking you.", "Instant").Relation);

    [Fact]
    public void Two_by_name() =>
        Assert.Equal(["mine worker", "power plant worker"], NodeWalker.Nodes(fixture.LowerAbility("if you control creatures named mine worker and power plant worker, draw a card.", "Sorcery")).OfType<Named>().Select(x => x.Name));

    [Fact]
    public void Exiled_with_it() =>
        Assert.Equal(3, Assert.IsType<Fixed>(One<CountCondition>("if three or more cards have been exiled with this artifact, draw a card.", "Artifact").Threshold).Value);

    /// <summary>"Except for krakens and serpents" after where they go.</summary>
    [Fact]
    public void Returned_except_for()
    {
        var all = Assert.IsType<ObjectSelector>(One<ChangeZone>("return all creatures to their owners' hands except for krakens and serpents.", "Sorcery").Objects);
        Assert.Equal(["Kraken", "Serpent"], all.Filter.Qualifiers.Where(x => x.Negated).Select(x => x.Quality));
    }

    [Theory]
    [InlineData("target creature gains protection from each of your opponents until end of turn.", "each of your opponents")]
    [InlineData("target creature gains protection from mana value 3 or greater until end of turn.", "mana value 3 or greater")]
    public void Protection_from_what_is_neither_kind_nor_color(string text, string from) =>
        Assert.Equal(from, One<KeywordInstance>(text, "Instant").Parameter);

    [Fact]
    public void Creatures_that_were_theirs()
    {
        var counted = Assert.IsType<ObjectSelector>(One<CountOf>("you gain life equal to the number of creatures you controlled that were destroyed this way.", "Sorcery").Of);
        Assert.Contains(counted.Filter.Qualifiers, x => x.Quality == "DestroyedThisWay");
        Assert.Equal(PlayerKind.You, Assert.IsType<PlayerSelector>(counted.Filter.Controller.Player).Kind);
    }

    /// <summary>"This creature and another target creature each get …": both.</summary>
    [Fact]
    public void Itself_and_a_target() =>
        Assert.Equal(2, Assert.IsType<Union>(One<Pump>("{r}{r}: this creature and another target creature each get +1/+0 until end of turn.").Objects).Members.Count);
}
