namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The pronoun for a copy given abilities or re-typed, "it" or a legend's "he" or "she": "except it has haste", "except he has hexproof", "and he's a legendary human mercenary villain creature".</summary>
public enum CopyPronoun
{
    It,
    He,
    She,
    [RegexPattern("the token")]
    TheToken
}
