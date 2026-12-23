namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Sigarda's Splendor, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Sigarda's Splendor</exampledoc>
[Fallback]
public class SigardasSplendorRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as this enchantment enters, note your life total"];

    // Its life total noted as it enters.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.AsEventHappens(new Ir.ObjectEvent(ThisCard, ["Enters"]), new Ir.NoteNumber(new Ir.LifeTotal(You))));
}
