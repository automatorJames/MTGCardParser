namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Garruk, Veiled Butcher, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Garruk, Veiled Butcher</exampledoc>
[Fallback]
public class GarrukVeiledButcherRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["for each opponent who didn't discard two nonland cards this way, you draw a card"];

    // Each opponent discards two; draw a card per opponent who didn't discard two nonland cards this way.
    public Ir.IrNode Means => new Ir.Draw(
        You,
        new Ir.CountOf(
            new Ir.PlayerSelector(
                Ir.PlayerKind.EachOpponent,
                Where: new Ir.CompareCount(
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                [Not(CardType.Land)],
                                With: [new Ir.Satisfying(new Ir.Happened(new Ir.ObjectEvent(null, ["Discarded"]), "ThisWay"))],
                                Zone: new("Graveyard", new Ir.Reference(null, "who"))))),
                    Ir.Comparison.Less,
                    2))));
}
