namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A trigger event: "you choose a creature as your ring-bearer", as the Ring tempts you and you control a creature.</summary>
/// <exampledoc>Call of the Ring</exampledoc>
/// <examplecapture>you choose a creature as your ring-bearer</examplecapture>
public class ChooseRingBearer : Glyph
{
    public override Nib[] Nibs => ["you choose a creature as your ring-bearer"];
}
