namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What is paid for a spell instead of its mana cost.</summary>
public enum InsteadOfMana
{
    [RegexPattern("paying life equal to (?:its|the spell's) mana value")]
    LifeEqualToManaValue,

    [RegexPattern(@"paying an amount of \{e\} equal to its mana value")]
    EnergyEqualToManaValue,

    [RegexPattern("discarding a card")]
    DiscardACard
}
