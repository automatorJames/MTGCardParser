namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What an animated permanent stops being: "that's no longer an equipment".</summary>
/// <exampledoc>Haunted Plate Mail</exampledoc>
/// <examplecapture>that's no longer an equipment</examplecapture>
[Dependent]
public class NoLongerOfKind : Glyph
{
    public override Nib[] Nibs => [Alt("that's", "that are"), "no longer", Opt(Pattern("an?")), Prop(Kind)];

    public CardAspect Kind { get; set; }
}
