namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Knollspine Invocation, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Knollspine Invocation</exampledoc>
[Fallback]
public class KnollspineInvocationRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{x}, discard a card with mana value x: this enchantment deals x damage to any target"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [
            new Ir.PayMana(["{x}"]),
            new Ir.ActionCost(
                new Ir.Discard(
                    You,
                    1,
                    new(
                        [Ir.ObjectKind.Card],
                        With: [new Ir.CharacteristicBound(["ManaValue"], new Ir.Variable("X"), Ir.Comparison.Equal)])))],
        new Ir.DealDamage(
            ThisCard,
            [new(new Ir.Variable("X"), new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Any])))]));
}
