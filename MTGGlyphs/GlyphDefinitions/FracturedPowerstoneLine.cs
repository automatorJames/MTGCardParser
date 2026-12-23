namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Fractured Powerstone, held whole with what it means.</summary>
/// <exampledoc>Fractured Powerstone</exampledoc>
[WholeLine]
public class FracturedPowerstoneLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: roll the planar die. activate only as a sorcery"];

    // Rolling the planar die does nothing without a planar deck (Planechase); the line lowers to nothing.
    public Ir.IrNode Means => Nothing;
}
