namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Lithomantic Barrage, held whole with what it means.</summary>
/// <exampledoc>Lithomantic Barrage</exampledoc>
[WholeLine]
public class LithomanticBarrageLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, " deals 1 damage to target creature or planeswalker. it deals 5 damage instead if that target is white and/or blue"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.DealDamage(
                ThisCard,
                [
                    new(
                        1,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([CardType.Creature, CardType.Planeswalker]),
                            Binding: "#1"))]),
            new Ir.Conditional(
                new Ir.ObjectIs(new Ir.Reference("#1", "that target"), [ManaColor.White, ManaColor.Blue], Tense: "Is"),
                new Ir.Instead(new Ir.DealDamage(ThisCard, [new(5, new Ir.Reference("#1", "that target"))])))));
}
