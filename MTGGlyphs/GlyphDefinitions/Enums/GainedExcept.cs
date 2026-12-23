namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What is kept from the abilities something has of others: "except mana abilities", "except for loyalty abilities", or a limit on them, "you may activate each of those abilities only once each turn".</summary>
public enum GainedExcept
{
    [RegexPattern("except mana abilities", "except for mana abilities")]
    ManaAbilities,

    [RegexPattern("except for loyalty abilities", "except loyalty abilities")]
    LoyaltyAbilities,

    [RegexPattern("each only once each turn")]
    OnlyOnceEachTurn
}
