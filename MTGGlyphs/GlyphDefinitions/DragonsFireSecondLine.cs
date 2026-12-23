namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Dragon's Fire, held whole with what it means.</summary>
/// <exampledoc>Dragon's Fire</exampledoc>
[WholeLine]
public class DragonsFireSecondLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, " deals 3 damage to target creature or planeswalker. if you revealed a dragon card or chose a dragon as you cast this spell, ", Nib.This, " deals damage equal to the power of that card or creature instead"];

    // 3 damage, or the beheld dragon's power.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Conditional(
            new Ir.WasCastWith(ThisCard, "AdditionalCostPaid"),
            new Ir.DealDamage(
                ThisCard,
                [
                    new(
                        new Ir.CharacteristicOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Those,
                                new(Qualifiers: [new("Beheld", Vocabulary: "ThisWayAction")])),
                            "Power"),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([CardType.Creature, CardType.Planeswalker]),
                            Binding: "#2"))]),
            new Ir.DealDamage(
                ThisCard,
                [
                    new(
                        3,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([CardType.Creature, CardType.Planeswalker]),
                            Binding: "#2"))])));
}
