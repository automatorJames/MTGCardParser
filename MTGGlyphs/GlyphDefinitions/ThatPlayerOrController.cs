namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Whoever an earlier "any target" was or whose permanent it was: "that player or that permanent's controller", "that permanent's controller or that player".</summary>
/// <exampledoc>Chain Lightning</exampledoc>
/// <examplecapture>that player or that permanent's controller</examplecapture>
[Dependent]
public class ThatPlayerOrController : Glyph
{
    public override Nib[] Nibs => [Alt("that player or that permanent's controller", "that permanent's controller or that player")];
}
