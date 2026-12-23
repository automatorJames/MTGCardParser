namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A token of what was chosen before: "a 1/1 creature token of the chosen color and type".</summary>
public enum TokenOfChosen
{
    [RegexPattern("of the chosen color and type")]
    ColorAndType,

    [RegexPattern("of the chosen color")]
    Color,

    [RegexPattern("of the chosen type")]
    Type
}
