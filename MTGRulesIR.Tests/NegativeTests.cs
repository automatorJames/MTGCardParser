namespace MTGRulesIR.Tests;

/// <summary>What an object isn't, doesn't have or doesn't share, said after its noun.</summary>
[Collection(nameof(GrammarCollection))]
public sealed class NegativeTests(GrammarFixture fixture)
{
    ObjectFilter Destroyed(string noun) =>
        Assert.IsType<ObjectSelector>(Assert.IsType<Destroy>(Assert.IsType<SpellAbility>(fixture.LowerAbility($"destroy target {noun}.", "Sorcery")).Effect).Objects).Filter;

    [Theory]
    [InlineData("creature that isn't enchanted", "Enchanted")]
    [InlineData("permanent that isn't legendary", "Legendary")]
    [InlineData("creature that isn't a god", "God")]
    [InlineData("creature that isn't a demon, devil, or imp", "Demon Devil Imp")]
    public void What_it_isnt_is_denied_each(string noun, string qualities)
    {
        var filter = Destroyed(noun);
        Assert.Equal(qualities.Split(' '), filter.Qualifiers.Select(x => x.Quality));
        Assert.All(filter.Qualifiers, x => Assert.True(x.Negated));
    }

    [Fact]
    public void What_it_doesnt_have_or_share()
    {
        Assert.True(Assert.IsType<OfChosen>(Assert.Single(Destroyed("creature that isn't of the chosen type").With)).Negated);
        Assert.True(Assert.IsType<SharesCharacteristic>(Assert.Single(Destroyed("creature that doesn't share a color with a creature you control").With)) is { Characteristic: "Color", Negated: true });
        Assert.True(Assert.IsType<SharesCharacteristic>(Assert.Single(Destroyed("creature that doesn't have the same name as a token you control").With)) is { Characteristic: "Name", Negated: true });
        Assert.True(Assert.IsType<HasKeywords>(Assert.Single(Destroyed("creature that doesn't have first strike, vigilance, or haste").With)) is { Negated: true, Keywords.Count: 3 });
        Assert.True(Assert.IsType<HasCountersCondition>(Assert.IsType<Satisfying>(Assert.Single(Destroyed("creature that doesn't have a +1/+1 counter on it").With)).Condition).Negated);
    }

    [Fact]
    public void Counters_removed_from_among_several()
    {
        var ability = Assert.IsType<ActivatedAbility>(fixture.LowerAbility("{2}, remove one or more +1/+1 counters from among creatures you control: draw a card."));
        var removal = Assert.IsType<RemoveCounters>(Assert.IsType<ActionCost>(ability.Costs[1]).Action);
        Assert.Equal(Quantifier.All, Assert.IsType<ObjectSelector>(removal.Objects).Quantifier);
        Assert.Equal(new Special("OneOrMore"), removal.Counters.Count);
    }
}
