namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Jace, Reality Sculptor, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Jace, Reality Sculptor</exampledoc>
[Fallback]
public class JaceRealitySculptorRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["activate only if there are twenty-five or more loyalty counters among jaces you control"];

    // Exiles all but each opponent's bottom card, with 25+ loyalty among your jaces.
    public Ir.IrNode Means => new Ir.ActivationLimits(
        [
            new(
                "If",
                If: new Ir.CompareCount(
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Counter],
                                [new("loyalty", Vocabulary: "CounterKind")],
                                With: [
                                    new Ir.Related(
                                        Ir.Relation.On,
                                        new Ir.ObjectSelector(
                                            Ir.Quantifier.All,
                                            new([CardType.Planeswalker], [PlaneswalkerType.Jace], YouControl)))]))),
                    Ir.Comparison.GreaterOrEqual,
                    25))]);
}
