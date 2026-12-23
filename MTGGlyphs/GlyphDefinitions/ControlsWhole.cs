namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Controlling everything of a sort: "you control a permanent of each color", "you control each creature on the battlefield with the greatest power".</summary>
/// <exampledoc>Spirit of Resistance</exampledoc>
/// <examplecapture>you control a permanent of each color</examplecapture>
[Dependent]
public class ControlsWhole : Glyph
{
    public override Nib[] Nibs => ["you control", Prop(Whole)];

    public ControlledWhole Whole { get; set; }
}
