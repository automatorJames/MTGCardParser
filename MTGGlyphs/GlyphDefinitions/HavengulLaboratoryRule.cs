namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Havengul Laboratory, held whole with what it means.</summary>
/// <exampledoc>Havengul Laboratory // Havengul Mystery</exampledoc>
[Fallback]
public class HavengulLaboratoryRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when the creature put onto the battlefield with havengul mystery leaves the battlefield, transform havengul mystery"];

    // Said with the line before.
    public Ir.IrNode Means => Nothing;
}
