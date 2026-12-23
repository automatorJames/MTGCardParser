namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Which abilities of other objects something has: "all activated abilities of", "all activated and triggered abilities of", "all loyalty abilities of".</summary>
public enum GainedCategory
{
    [RegexPattern("activated and triggered")]
    ActivatedAndTriggered,

    [RegexPattern("activated")]
    Activated,

    [RegexPattern("triggered")]
    Triggered,

    [RegexPattern("loyalty")]
    Loyalty
}
