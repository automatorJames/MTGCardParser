namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A die by how many sides it has: "six-sided".</summary>
/// <exampledoc>Clown Car</exampledoc>
/// <examplecapture>six-sided</examplecapture>
public enum DieSides
{
    [RegexPattern("four-sided")]
    Four = 4,

    [RegexPattern("six-sided")]
    Six = 6,

    [RegexPattern("eight-sided")]
    Eight = 8,

    [RegexPattern("ten-sided")]
    Ten = 10,

    [RegexPattern("twelve-sided")]
    Twelve = 12,

    [RegexPattern("twenty-sided")]
    Twenty = 20
}
