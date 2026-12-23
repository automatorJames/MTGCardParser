namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Irencrag Feat, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Irencrag Feat</exampledoc>
[Fallback]
public class IrencragFeatRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["add seven {r}"];
}
