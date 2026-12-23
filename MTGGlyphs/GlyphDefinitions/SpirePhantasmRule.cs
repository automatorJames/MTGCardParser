namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Spire Phantasm, held whole with what it means.</summary>
/// <exampledoc>Spire Phantasm</exampledoc>
[Fallback]
public class SpirePhantasmRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, if you guessed correctly for a card named ", Nib.This, ", draw a card"];

    // Nothing was drafted, so nothing was noted or set aside: a number noted is 0, and there is no such card, name or player.
    public Ir.IrNode Means => Nothing;
}
