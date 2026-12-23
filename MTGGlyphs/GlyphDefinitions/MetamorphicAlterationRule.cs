namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Metamorphic Alteration, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Metamorphic Alteration</exampledoc>
[Fallback]
public class MetamorphicAlterationRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["enchanted creature is a copy of the chosen creature"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.BecomeCopy(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])),
            new Ir.ObjectSelector(Ir.Quantifier.Those, new([CardType.Creature], [Ir.Provenance.Chosen])),
            "Becomes"));
}
