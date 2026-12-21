namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"the result": the number a die roll just came up, as a quantity ("draw cards equal to the result", "where x is the result").</summary>
/// <exampledoc>Ancient Silver Dragon</exampledoc>
/// <examplecapture>the result</examplecapture>
public class RollResult : Glyph
{
    public override Nib[] Nibs => [Alt("the", "that"), Prop(Other), "result"];

    /// <summary>"Roll two d6 and choose one result … equal to the other result": the die not chosen.</summary>
    [Optional]
    [RegexPattern("other")]
    public bool? Other { get; set; }
}
