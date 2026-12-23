namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Spectra Ward, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Spectra Ward</exampledoc>
[Fallback]
public class SpectraWardRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this effect doesn't remove auras"];

    // 'this effect doesn't remove auras' not modeled.
    public Ir.IrNode Means => Nothing;
}
