namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Shatterskull Smashing, held whole with what it means.</summary>
/// <exampledoc>Shatterskull Smashing // Shatterskull, the Hammer Pass</exampledoc>
[WholeLine]
public class ShatterskullSmashingLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["shatterskull smashing deals x damage divided as you choose among up to two target creatures and/or planeswalkers. if x is 6 or more, shatterskull smashing deals twice x damage divided as you choose among them instead"];

    // Literals ShatterskullSmashingRule, ShatterskullSmashingRule2.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.DealDamage(
                ThisCard,
                [
                    new(
                        new Ir.Variable("X"),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([CardType.Creature, CardType.Planeswalker]),
                            2,
                            true,
                            Binding: "#1"))],
                "AsYouChoose"),
            new Ir.Conditional(
                new Ir.CompareCount(new Ir.Variable("X"), Ir.Comparison.GreaterOrEqual, 6),
                new Ir.Instead(
                    new Ir.DealDamage(
                        ThisCard,
                        [new(new Ir.Scaled(new Ir.Variable("X"), "Twice"), new Ir.Reference("#1", "them"))],
                        "AsYouChoose")))));
}
