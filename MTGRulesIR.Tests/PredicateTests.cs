namespace MTGRulesIR.Tests;

/// <summary>Filter narrowings land in the typed Predicate family, with the relation said where the narrowing is a selector.</summary>
[Collection(nameof(GrammarCollection))]
public sealed class PredicateTests(GrammarFixture fixture)
{
    static ObjectFilter FilterOfFirstSelector(Ability ability) =>
        NodeWalker.Nodes(ability).OfType<ObjectSelector>().First().Filter;

    [Fact]
    public void CountersOnThisAreRelatedOn()
    {
        var ability = fixture.LowerAbility("{t}: add {b} for each charge counter on this artifact", "Artifact");

        var filter = NodeWalker.Nodes(ability).OfType<ObjectSelector>().First(x => x.Filter.Kinds?.Any(k => k.Value == "Counter") == true).Filter;
        var related = Assert.IsType<Related>(Assert.Single(filter.With));
        Assert.Equal(Relation.On, related.Relation);
        Assert.IsType<Self>(related.To);
    }

    [Fact]
    public void CardsFromAmongThemAreRelatedAmong()
    {
        var rules = fixture.Lower("reveal the top four cards of your library. put a creature card from among them into your hand", "Sorcery");

        var among = rules.Lines[0].Abilities.SelectMany(NodeWalker.Nodes).OfType<Related>().Single(x => x.Relation == Relation.Among);
        Assert.IsType<Reference>(among.To);
    }

    [Fact]
    public void WithKeywordsIsAPredicate()
    {
        var ability = fixture.LowerAbility("destroy target creature with flying", "Instant");

        var filter = FilterOfFirstSelector(ability);
        var has = Assert.IsType<HasKeywords>(Assert.Single(filter.With));
        Assert.Equal(["Flying"], has.Keywords);
    }

    [Fact]
    public void OfTheChosenTypeIsOfChosen()
    {
        var ability = fixture.LowerAbility("creatures you control of the chosen type get +1/+1", "Enchantment");

        var filter = FilterOfFirstSelector(ability);
        Assert.Equal("OfTheChosenType", Assert.IsType<OfChosen>(Assert.Single(filter.With)).Characteristic);
    }

    [Fact]
    public void SpellCastDuringATurnIsCastDuring()
    {
        var ability = fixture.LowerAbility("whenever you cast a spell during an opponent's turn, draw a card", "Enchantment");

        var during = NodeWalker.Nodes(ability).OfType<CastDuring>().Single();
        Assert.NotNull(during.Phase);
    }

    [Fact]
    public void NarrowingWithoutARuleIsAnOpaquePredicate()
    {
        var rules = fixture.Lower("creatures blocking or blocked by this creature have lifelink");

        var line = rules.Lines[0];
        Assert.True(line.EngineClosed || !line.FullyLowered);
        Assert.DoesNotContain(line.Open ?? [], x => x.StartsWith("ObjectFilter.With"));
    }

    // Sweep backlog (ovr 661): "target land or nonblack creature" (Befoul) was lowered as a creature that's a land or
    // nonblack, so a land couldn't be its target. A type listed before the last item is a kind of its own.
    [Theory]
    [InlineData("destroy target land or nonblack creature.", "Land:|Creature:nonBlack")]
    [InlineData("destroy target artifact or tapped creature.", "Artifact:|Creature:Tapped")]
    [InlineData("exile target creature, vehicle, or nonbasic land.", "Creature:|Vehicle:|Land:nonBasic")]
    public void A_listed_type_before_the_last_item_is_a_kind_of_its_own(string text, string kinds)
    {
        var rules = fixture.Lower(text, "Instant");
        var target = rules.Lines[0].Abilities.SelectMany(NodeWalker.Nodes).OfType<ObjectSelector>().First(x => x.Quantifier == Quantifier.Target);
        Assert.Null(target.Filter.Kinds);
        Assert.Equal(kinds, string.Join("|", target.Filter.With.OfType<QualifiedKind>().Select(x => x.Kind.Value + ":" + string.Join(",", x.Qualifiers.Select(q => (q.Negated ? "non" : "") + q.Quality)))));
    }

    // Negative cases: "a black or artifact creature" (Soldevi Adnate) is a creature either way, and so is "each other creature
    // you control that's a wolf or a werewolf" (Immerwolf), where every item is a type.
    [Theory]
    [InlineData("sacrifice a black or artifact creature: add {b}.")]
    [InlineData("each other creature you control that's a wolf or a werewolf gets +1/+1.")]
    public void A_choice_of_qualifiers_still_narrows_the_noun(string text)
    {
        var rules = fixture.Lower(text, "Creature");
        var sacrificed = rules.Lines[0].Abilities.SelectMany(NodeWalker.Nodes).OfType<ObjectSelector>().First(x => x.Filter?.Kinds is { Count: > 0 });
        Assert.Equal("Creature", Assert.Single(sacrificed.Filter.Kinds).Value);
        Assert.Contains(sacrificed.Filter.With, x => x is QualifierChoice);
    }
}
