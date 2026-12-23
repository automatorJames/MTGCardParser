namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Mirror Gallery, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Mirror Gallery</exampledoc>
[Fallback]
public class MirrorGalleryRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["the \"legend rule\" doesn't apply"];

    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.LegendRuleOff());
}
