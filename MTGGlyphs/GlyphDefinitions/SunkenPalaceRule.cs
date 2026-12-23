namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Sunken Palace, held whole with what it means.</summary>
/// <exampledoc>Sunken Palace</exampledoc>
[Fallback]
public class SunkenPalaceRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["(mana abilities can't be copied"];

    public Ir.IrNode Means => Nothing;
}
