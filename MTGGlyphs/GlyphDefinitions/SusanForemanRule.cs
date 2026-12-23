namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Susan Foreman, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Susan Foreman</exampledoc>
/// <examplecapture>if you would planeswalk, instead look at the top two cards of your planar deck, put one on the bottom of your planar deck and the other on top, then planeswalk</examplecapture>
[Fallback]
public class SusanForemanRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you would planeswalk, instead look at the top two cards of your planar deck, put one on the bottom of your planar deck and the other on top, then planeswalk"];

    // There is no planar deck to planeswalk with (Planechase); the line lowers to nothing.
    public Ir.IrNode Means => Nothing;
}
