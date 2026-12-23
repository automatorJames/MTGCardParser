namespace MTGRulesIR.Tests;

/// <summary>Damage that is prevented, doubled or dealt otherwise: who deals it, to whom, of which kind, and for how long.</summary>
[Collection(nameof(GrammarCollection))]
public sealed class DamageWordingTests(GrammarFixture fixture)
{
    T One<T>(string text, string types = "Creature") where T : class => Assert.Single(NodeWalker.Nodes(fixture.LowerAbility(text, types)).OfType<T>());

    [Theory]
    [InlineData("if a source you control would deal noncombat damage to a permanent or player this turn, it deals double that damage instead.", true)]
    [InlineData("if a source you control would deal damage this turn to an opponent or a permanent an opponent controls, it deals triple that damage instead.", true)]
    [InlineData("if any source would deal 1 or more damage to a permanent or player this turn, it deals 2 damage to that permanent or player instead.", true)]
    [InlineData("if a source you control would deal damage to a permanent or player, it deals double that damage to that permanent or player instead.", false)]
    public void For_the_turn_where_it_says_so(string text, bool turn) => Assert.Equal(turn, One<Replacement>(text, "Instant").Duration is ThisTurn);

    [Theory]
    [InlineData("double all damage that red sources you control would deal.", "Source")]
    [InlineData("double all damage that creatures you control with counters on them would deal.", "Creature")]
    public void Double_all_damage(string text, string kind)
    {
        var replacement = One<Replacement>(text);
        Assert.Equal(kind, Assert.Single(Assert.IsType<ObjectSelector>(Assert.IsType<WouldHappen>(replacement.Would).Subject).Filter.Kinds).Value);
        Assert.Equal("Twice", Assert.Single(NodeWalker.Nodes(replacement.Instead).OfType<Adjusted>()).Factor);
    }

    [Fact]
    public void The_next_time_it_would_be_dealt()
    {
        var replacement = One<Replacement>("the next time damage would be dealt to target creature this turn, destroy that creature instead.", "Instant");
        Assert.True(replacement.NextTime);
        Assert.IsType<Destroy>(Assert.IsType<Instead>(replacement.Instead).Effect);
    }

    [Theory]
    [InlineData("if noncombat damage would be dealt to this creature, prevent that damage.", "Noncombat")]
    [InlineData("if combat damage would be dealt to this creature, prevent that damage.", "Combat")]
    [InlineData("if damage would be dealt to this creature, prevent that damage.", null)]
    public void Of_which_kind(string text, string kind) => Assert.Equal(kind, One<DealDamage>(text).Kind);

    [Theory]
    [InlineData("prevent all combat damage blue creatures and black creatures would deal this turn.")]
    [InlineData("prevent all damage that would be dealt this turn by black sources and red sources.")]
    public void By_either_group(string text) => Assert.Equal(2, Assert.IsType<Union>(One<PreventDamage>(text, "Instant").Source).Members.Count);

    [Theory]
    [InlineData("prevent all damage that would be dealt this turn by black and/or red sources.")]
    [InlineData("the next time a black or red source of your choice would deal damage to you this turn, prevent that damage.")]
    public void Of_either_color(string text) => 
        Assert.Equal(["Black", "Red"], NodeWalker.Nodes(fixture.LowerAbility(text, "Instant")).OfType<QualifierChoice>().First().Options.Select(x => x.Quality));

    [Fact]
    public void With_an_odd_mana_value() =>
        Assert.Equal("Odd", Assert.Single(Assert.IsType<ObjectSelector>(One<WouldHappen>("if a source you control with an odd mana value would deal damage to a permanent or player, it deals double that damage to that permanent or player instead.").Subject).Filter.Qualifiers).Quality);
}
