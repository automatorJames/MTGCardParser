namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What objects have in common, with its article: "a creature type", "a color", "a card type", or "a permanent type", as in "that share a card type" or "that share a color with it".</summary>
public enum SharedAspect
{
    [RegexPattern("a creature type", "at least one creature type")]
    CreatureType,

    [RegexPattern("a color", "at least one color")]
    Color,

    [RegexPattern("a card type")]
    CardType,

    [RegexPattern("a land type")]
    LandType,

    [RegexPattern("a permanent type")]
    PermanentType,
    [RegexPattern("a color or mana value")]
    ColorOrManaValue,
    [RegexPattern("no creature types")]
    DifferentCreatureTypes
}
