namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What opens the second of three changes to a copy: "it's a", "it's", "he's", "they're".</summary>
public enum CopyIsAlso
{
    [RegexPattern("(it|he|she)'s an?", "(it|he|she)'s", "they're an?", "they're")]
    ItIs
}
