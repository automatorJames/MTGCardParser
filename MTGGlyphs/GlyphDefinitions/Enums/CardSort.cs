namespace MTGGlyphs.GlyphDefinitions;

/// <summary>One of the sorts a card may be of, each said in full: "instant cards", "are sorcery cards", "a card that has an adventure".</summary>
public enum CardSort
{
    [RegexPattern("(?:are |an )?instant cards?")]
    Instant,

    [RegexPattern("(?:are |a )?sorcery cards?")]
    Sorcery,

    [RegexPattern("(?:are |an )?artifact cards?")]
    Artifact,

    [RegexPattern("(?:are |a )?creature cards?")]
    Creature,

    [RegexPattern("(?:are |an )?enchantment cards?")]
    Enchantment,

    [RegexPattern("(?:are |a )?land cards?")]
    Land,

    [RegexPattern("(?:a card that has|has|have) an adventure")]
    Adventure
}
