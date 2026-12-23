namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Manifest Dread, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Manifest Dread</exampledoc>
[Fallback]
public class ManifestDreadCardRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This];

    public Ir.IrNode Means => new Ir.SpellAbility(new Ir.KeywordAction([new("ManifestDread")]));
}
