namespace MTGRulesIR.Tests;

[Collection(nameof(GrammarCollection))]
public sealed class CopyChangeTests(GrammarFixture fixture)
{
    [Fact]
    public void CopyGainsFlyingAndLosesLegendary()
    {
        var spell = fixture.LowerAbility("create a token that's a copy of target creature you control, except the token has flying and it isn't legendary.", "Sorcery");
        Assert.True(spell is SpellAbility { Effect: CreateTokens { Token: TokenCopy
        {
            Of: ObjectSelector { Quantifier: Quantifier.Target },
            Exceptions: [Pump { Keywords: [{ Keyword: "Flying" }] }, BecomesAspect { Negated: true, Aspects: [{ Value: "Legendary" }] }]
        } } });
    }

    [Fact]
    public void BothCopiesGetTheNewStatsAndLoseLegendary()
    {
        var trigger = fixture.LowerAbility("whenever another nontoken ooze creature you control dies, create two tokens that are copies of that creature, except they're 2/2 and they aren't legendary.");
        Assert.True(trigger is TriggeredAbility { Effect: CreateTokens { Count: Fixed { Value: 2 }, Token: TokenCopy
        {
            Exceptions: [Animate { Power: Fixed { Value: 2 }, Toughness: Fixed { Value: 2 } },
                BecomesAspect { Negated: true, Aspects: [{ Value: "Legendary" }] }]
        } } });
    }

    [Fact]
    public void DragonStatsTypeAndFlyingAreCopiableValues()
    {
        var ability = fixture.LowerAbility("project image \u2014 when this creature enters, create two tokens that are copies of target noncreature permanent, except they're 3/3 dragon creatures in addition to their other types, and they have flying.");
        var trigger = Assert.IsType<TriggeredAbility>(Assert.IsType<FlavorAbility>(ability).Ability);
        var create = Assert.IsType<CreateTokens>(trigger.Effect);
        Assert.Equal(new Fixed(2), create.Count);
        Assert.True(create.Token is TokenCopy
        {
            Exceptions: [Animate { InAddition: true, Power: Fixed { Value: 3 }, Toughness: Fixed { Value: 3 }, Types: ["Creature"], Subtypes: ["Dragon"] },
                Pump { Keywords: [{ Keyword: "Flying" }] }]
        });
    }

    [Fact]
    public void AKeywordAloneDoesNotRemoveLegendary()
    {
        var spell = fixture.LowerAbility("create a token that's a copy of target creature you control, except it has flying.", "Sorcery");
        Assert.True(spell is SpellAbility { Effect: CreateTokens { Token: TokenCopy { Exceptions: [Pump { Keywords: [{ Keyword: "Flying" }] }] } } });
    }
}
