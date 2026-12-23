namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Light Up the Night, held whole with what it means.</summary>
/// <exampledoc>Light Up the Night</exampledoc>
[WholeLine]
public class LightUpTheNightLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, " deals x damage to any target. it deals x plus 1 damage instead if that target is a creature or planeswalker"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.DealDamage(
                ThisCard,
                [new(new Ir.Variable("X"), new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Any]), Binding: "#1"))]),
            new Ir.Conditional(
                new Ir.IsKind(new Ir.Reference("#1", "that target"), [CardType.Creature, CardType.Planeswalker]),
                new Ir.Instead(
                    new Ir.DealDamage(
                        ThisCard,
                        [new(new Ir.Adjusted(new Ir.Variable("X"), Adjustment: 1), new Ir.Reference("#1", "that target"))])))));
}
