namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Close Encounter, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Close Encounter</exampledoc>
[Fallback]
public class CloseEncounterRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as an additional cost to cast this spell, choose a creature you control or a warped creature card you own in exile"];

    // Choose one of yours on the battlefield or a warped card in exile.
    public Ir.IrNode Means => new Ir.AdditionalCost(
        ThisCard,
        new Ir.ActionCost(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.Union(
                        [
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new([CardType.Creature], Controller: YouControl),
                                Binding: "#chosen"),
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new(
                                    [Ir.ObjectKind.Card],
                                    [CardType.Creature, new("Warped", Vocabulary: "PermanentDesignation")],
                                    new(You, "Own"),
                                    Zone: new("Exile")))],
                        Ir.Connective.Or)])));
}
