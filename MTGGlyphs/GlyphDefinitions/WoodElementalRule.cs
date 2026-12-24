namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Wood Elemental, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Wood Elemental</exampledoc>
[Fallback]
public class WoodElementalRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, "'s power and toughness are each equal to the number of forests sacrificed as it entered"];

    // The number the entering sacrifice recorded, as for what a creature devoured.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.SetStats(
            ThisCard,
            "PowerAndToughness",
            new Ir.CountOf(
                new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Permanent], With: [new Ir.Related(Ir.Relation.DevouredBy, ThisCard)])))));
}
