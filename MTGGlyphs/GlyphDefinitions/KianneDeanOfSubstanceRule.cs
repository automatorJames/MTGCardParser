namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Kianne, Dean of Substance // Imbraham, Dean of Theory, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Kianne, Dean of Substance // Imbraham, Dean of Theory</exampledoc>
[Fallback]
public class KianneDeanOfSubstanceRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["put a +1/+1 counter on it for each different mana value among nonland cards you own in exile with study counters on them"];

    // A fractal with a counter for each different mana value among your studied exiled nonland cards.
    public Ir.IrNode Means => new Ir.PutCounters(
        new Ir.ObjectSelector(Ir.Quantifier.Those, new()),
        new(
            "+1/+1",
            new Ir.DistinctCount(
                "ManaValues",
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [Ir.ObjectKind.Card],
                        [Not(CardType.Land)],
                        new(You, "Own"),
                        [new Ir.WithCounters(new("study", 1))],
                        new("Exile"))))));
}
