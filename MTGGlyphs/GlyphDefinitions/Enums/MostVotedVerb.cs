namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What is done to the objects with the most votes.</summary>
public enum MostVotedVerb
{
    [RegexPattern("exile")]
    Exile,

    [RegexPattern("destroy")]
    Destroy,

    [RegexPattern("return")]
    Return
}
