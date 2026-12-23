namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Hellkite Hatchling, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Hellkite Hatchling</exampledoc>
[Fallback]
public class HellkiteHatchlingRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this creature has flying and trample if it devoured a creature"];

    // The creatures it devoured are counted as Marrow Chomper counts them.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(ThisCard, Keywords: [new("Flying"), new("Trample")]),
        new Ir.CompareCount(
            new Ir.CountOf(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Creature], With: [new Ir.Related(Ir.Relation.DevouredBy, ThisCard)]))),
            Ir.Comparison.GreaterOrEqual,
            1));
}
