namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Something a player does by number, whose amount is said afterwards: "draw cards", "lose life", "gain life", "discard cards", "mill cards".</summary>
public enum TalliedAction
{
    [RegexPattern("draws? cards")]
    Draw,

    [RegexPattern("loses? life")]
    LoseLife,

    [RegexPattern("gains? life")]
    GainLife,

    [RegexPattern("discards? cards")]
    Discard,

    [RegexPattern("mills? cards")]
    Mill
}
