namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Zimone, All-Questioning, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Zimone, All-Questioning</exampledoc>
/// <examplecapture>if a land entered the battlefield under your control this turn and you control a prime number of lands, create primo, the indivisible, a legendary 0/0 green and blue fractal creature token, then put that many +1/+1 counters on it</examplecapture>
[Dependent]
public class ZimoneAllQuestioningEffect2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if a land entered the battlefield under your control this turn and you control a prime number of lands, create primo, the indivisible, a legendary 0/0 green and blue fractal creature token, then put that many +1/+1 counters on it"];

    // Primo, with a counter per land, at your end step when a land entered and your land count is prime.
    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.And(
            [
                new Ir.Happened(
                    new Ir.ObjectEvent(
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Land]), Binding: "#1"),
                        ["Entered"],
                        You),
                    "ThisTurn"),
                new Ir.CompareCount(
                    new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land], Controller: YouControl))),
                    Ir.Comparison.Prime,
                    0)]),
        Steps(
            new Ir.CreateTokens(
                new Ir.TokenSpec(["Creature"], ["Fractal"], ["Green", "Blue"], 0, 0, "Primo, the Indivisible", Legendary: true),
                1),
            new Ir.PutCounters(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new()),
                new(
                    "+1/+1",
                    new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land], Controller: YouControl)))))));
}
