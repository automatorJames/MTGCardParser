namespace MTGRulesIR.Tests;

/// <summary>Amounts said after "where x is" and elsewhere, in words of no one card (Rules.Amounts), and the order glyphs are tried in.</summary>
[Collection(nameof(GrammarCollection))]
public class AmountTests(GrammarFixture fixture)
{
    [Theory]
    [InlineData("your speed", typeof(Speed))]
    [InlineData("the number of creatures you control as you activate this ability", typeof(CountOf))]
    [InlineData("the greatest power among creatures you control as this ability resolves", typeof(Extreme))]
    [InlineData("the number of planeswalker types among planeswalkers you control", typeof(DistinctCount))]
    [InlineData("the number of different kinds of counters among creatures you control", typeof(DistinctCount))]
    [InlineData("the number of opponents who control an artifact", typeof(CountOf))]
    [InlineData("the total mana value of cards you own in exile", typeof(TotalOf))]
    [InlineData("the number of players being attacked", typeof(Special))]
    [InlineData("the amount of {e} paid this way", typeof(Special))]
    public void An_amount_after_where_x_is(string amount, Type kind)
    {
        var line = Assert.Single(fixture.Lower($"when this creature enters, draw x cards, where x is {amount}.").Lines);
        Assert.Empty(line.Opaque);
        Assert.Empty(line.Open);
        var let = Assert.IsType<LetVariable>(Assert.IsType<TriggeredAbility>(Assert.Single(line.Abilities)).Effect);
        Assert.IsType(kind, let.Definition);
    }

    /// <summary>The "and" is the token's own, whichever of the two glyphs is the longer.</summary>
    [Fact]
    public void A_token_with_two_keywords_is_not_two_actions() =>
        Assert.IsType<CreateTokens>(Assert.IsType<TriggeredAbility>(fixture.LowerAbility(
            "when this creature enters, create a 1/1 colorless insect artifact creature token with flying and haste named hornet.")).Effect);

    [Theory]
    [InlineData("create the tiger god, a legendary 4/4 green cat god creature token with flying and \"when this token dies, draw a card.\"")]
    [InlineData("create two 1/1 green insect creature tokens with flying and \"when this token dies, draw a card.\"")]
    public void A_tokens_quoted_ability_is_its_own(string text)
    {
        var token = Assert.IsType<TokenSpec>(Assert.IsType<CreateTokens>(Assert.IsType<SpellAbility>(fixture.LowerAbility(text, "Sorcery")).Effect).Token);
        Assert.Equal("Flying", Assert.Single(token.Keywords).Keyword);
        Assert.IsType<TriggeredAbility>(Assert.Single(token.Abilities));
    }

    [Theory]
    [InlineData("when this creature enters and when you sacrifice it, draw a card.")]
    [InlineData("when you cast this spell and whenever this creature attacks, draw a card.")]
    [InlineData("whenever another creature you control dies and whenever you gain life, draw a card.")]
    [InlineData("when this enchantment enters and at the beginning of your upkeep, draw a card.")]
    public void One_ability_with_two_triggers(string text) =>
        Assert.Equal(2, Assert.IsType<EitherEvent>(Assert.IsType<TriggeredAbility>(fixture.LowerAbility(text)).Trigger).Events.Count);

    /// <summary>A literal that holds one card's clause is tried after every general glyph, the ones that ask to be tried late included.</summary>
    [Fact]
    public void Card_specific_literals_come_last()
    {
        var order = fixture.Grammar.TopLevelTypes.Select(x => x.IsAssignableTo(typeof(MTGGlyphs.GlyphDefinitions.ICardSpecific))).ToList();
        var general = fixture.Grammar.TopLevelTypes.ToList().IndexOf(typeof(MTGGlyphs.GlyphDefinitions.WhereXIs));
        Assert.True(general >= 0);
        Assert.True(general < fixture.Grammar.TopLevelTypes.ToList().IndexOf(typeof(MTGGlyphs.GlyphDefinitions.AbandonedSarcophagusRule)));
        Assert.True(order.Count(x => x) > 1000);
    }
}
