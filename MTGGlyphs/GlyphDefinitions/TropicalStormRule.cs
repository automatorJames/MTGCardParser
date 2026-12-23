namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Tropical Storm, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Tropical Storm</exampledoc>
[Fallback]
public class TropicalStormRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, "deals x damage to each creature with flying and 1 additional damage to each blue creature"];

    // The additional damage as a second damage step.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.DealDamage(
                ThisCard,
                [
                    new(
                        new Ir.Variable("X"),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Each,
                            new([CardType.Creature], With: [new Ir.HasKeywords(["Flying"])]),
                            Binding: "#1"))]),
            new Ir.DealDamage(
                ThisCard,
                [new(1, new Ir.ObjectSelector(Ir.Quantifier.Each, new([CardType.Creature], [ManaColor.Blue]), Binding: "#2"))])));
}
