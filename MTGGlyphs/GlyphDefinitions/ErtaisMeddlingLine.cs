namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ertai's Meddling, held whole with what it means.</summary>
/// <exampledoc>Ertai's Meddling</exampledoc>
[WholeLine]
public class ErtaisMeddlingLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each of that player's upkeeps, if that card is exiled, remove a delay counter from it. if the card has no delay counters on it, the player puts it onto the stack as a copy of the original spell"];

    // Carried by the line before.
    public Ir.IrNode Means => Nothing;
}
