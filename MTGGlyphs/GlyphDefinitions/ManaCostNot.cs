namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"{c} wasn't spent".</summary>
/// <exampledoc>Wumpus Aberration</exampledoc>
/// <examplecapture>{c} wasn't spent</examplecapture>
[Dependent]
public class ManaCostNot : Glyph
{
    public override Nib[] Nibs => [Prop(Cost), "wasn't spent"];

    public ManaCost Cost { get; set; }
}
