namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Not of This World, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Not of This World</exampledoc>
[Fallback]
public class NotOfThisWorldRule2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this spell costs {7} less to cast if it targets a spell or ability that targets a creature you control with power 7 or greater"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CostModification(
            ThisCard,
            new(["{7}"]),
            "Less",
            "Cast",
            Condition: new Ir.Targets(
                ThisCard,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new(
                        [Ir.ObjectKind.Spell, Ir.ObjectKind.Ability],
                        With: [
                            new Ir.Targeting(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Any,
                                    new(
                                        [CardType.Creature],
                                        Controller: YouControl,
                                        With: [new Ir.CharacteristicBound(["Power"], 7, Ir.Comparison.GreaterOrEqual)])))])))));
}
