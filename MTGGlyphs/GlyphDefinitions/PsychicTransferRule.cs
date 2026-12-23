namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Psychic Transfer, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Psychic Transfer</exampledoc>
[Fallback]
public class PsychicTransferRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if the difference between your life total and target player's life total is 5 or less, exchange life totals with that player"];

    // Mirror Universe's exchange, if the two life totals are within five of each other (Arithmetic Difference).
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Conditional(
            new Ir.CompareCount(
                new Ir.Arithmetic(
                    new Ir.LifeTotal(You),
                    "Difference",
                    new Ir.LifeTotal(new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1"))),
                Ir.Comparison.LessOrEqual,
                5),
            new Ir.ExchangeLifeTotals(You, new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1"))));
}
