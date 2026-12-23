namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Regenerate, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Regenerate</exampledoc>
[Fallback]
public class RegenerateRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, "target creature"];

    public Ir.IrNode Means => new Ir.SpellAbility(new Ir.Regenerate(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]))));
}
