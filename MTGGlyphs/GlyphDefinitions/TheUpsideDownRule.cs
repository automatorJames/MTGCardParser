namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of The Upside Down, held whole with what it means.</summary>
/// <exampledoc>The Upside Down</exampledoc>
[Fallback]
public class TheUpsideDownRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when the creature put onto the battlefield with ", Nib.This, " leaves the battlefield, transform ", Nib.This];

    // In the line before.
    public Ir.IrNode Means => Nothing;
}
