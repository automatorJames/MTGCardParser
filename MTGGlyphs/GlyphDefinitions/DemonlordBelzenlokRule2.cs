namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Demonlord Belzenlok, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Demonlord Belzenlok</exampledoc>
[Fallback]
public class DemonlordBelzenlokRule2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, "deals 1 damage to you for each card put into your hand this way"];

    // Repeats while the card found costs 4 or more; 1 damage to you per card put into your hand.
    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.CompareCount(
            new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Not(CardType.Land)]))),
            Ir.Comparison.GreaterOrEqual,
            1),
        new Ir.DealDamage(ThisCard, [new(1, You)]));
}
