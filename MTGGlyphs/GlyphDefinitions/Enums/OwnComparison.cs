namespace MTGGlyphs.GlyphDefinitions;

/// <summary>How one characteristic of an object compares with another of the same object: "equal to", "greater than", "less than".</summary>
public enum OwnComparison
{
    [RegexPattern("equal to")]
    Equal,

    [RegexPattern("greater than")]
    Greater,

    [RegexPattern("less than")]
    Less
}
