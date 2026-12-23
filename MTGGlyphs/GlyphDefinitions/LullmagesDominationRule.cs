namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Lullmage's Domination, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Lullmage's Domination</exampledoc>
[Fallback]
public class LullmagesDominationRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this spell costs {3} less to cast if it targets a creature whose controller has eight or more cards in their graveyard"];

    // The spell's own cost change if it targets a creature whose controller has eight or more cards in their graveyard, the graveyard being that of the creature judged.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CostModification(
            ThisCard,
            new(["{3}"]),
            "Less",
            "Cast",
            Condition: new Ir.Targets(
                ThisCard,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new(
                        [CardType.Creature],
                        With: [
                            new Ir.Satisfying(
                                new Ir.CountCondition(
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new(
                                            [Ir.ObjectKind.Card],
                                            Zone: new(
                                                "Graveyard",
                                                new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference(null, "who"))))),
                                    Ir.Comparison.GreaterOrEqual,
                                    8))])))));
}
