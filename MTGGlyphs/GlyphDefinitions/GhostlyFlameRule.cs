namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Ghostly Flame, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Ghostly Flame</exampledoc>
[Fallback]
public class GhostlyFlameRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["black and/or red permanents and spells are colorless sources of damage"];

    // Black and red sources deal damage as colorless sources.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.DamageSourcesColorless(
            new Ir.ObjectSelector(Ir.Quantifier.All, new(With: [new Ir.QualifierChoice([ManaColor.Black, ManaColor.Red])]))));
}
