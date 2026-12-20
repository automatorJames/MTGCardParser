namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Planechase's move to the next plane offered as a sentence of its own: "you may planeswalk". Without a planar deck it does nothing.</summary>
/// <exampledoc>Start the TARDIS</exampledoc>
/// <examplecapture>you may planeswalk</examplecapture>
public class MayPlaneswalk : Glyph
{
    public override Nib[] Nibs => ["you may planeswalk"];
}
