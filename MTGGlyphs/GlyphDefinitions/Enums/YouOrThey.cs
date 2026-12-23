namespace MTGGlyphs.GlyphDefinitions;

/// <summary>You, or the player being spoken of.</summary>
public enum YouOrThey
{
    You,

    [RegexPattern("they", "that player")]
    They
}
