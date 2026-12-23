namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Where cards counted in a graveyard came from: "from anywhere", "from their library", "from your hand or library".</summary>
public enum CardOrigin
{
    Anywhere,

    [RegexPattern("(?:their|your) library")]
    Library,

    [RegexPattern("(?:their|your) hand or library")]
    HandOrLibrary
}
