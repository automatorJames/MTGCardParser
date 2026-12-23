namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Tapped or not, as a word before a noun.</summary>
public enum TapWord
{
    [RegexPattern("untapped")]
    Untapped,

    [RegexPattern("tapped")]
    Tapped
}
