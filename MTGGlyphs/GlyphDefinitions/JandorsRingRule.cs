namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Jandor's Ring, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Jandor's Ring</exampledoc>
[Fallback]
public class JandorsRingRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{2}, {t}, discard the last card you drew this turn: draw a card"];

    // Discard the last card you drew this turn as part of the activation cost to draw a card.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [
            new Ir.PayMana(["{2}"]),
            new Ir.TapSelf(),
            new Ir.ActionCost(
                new Ir.Discard(You, 1, new([Ir.ObjectKind.Card], [new("LastDrawnThisTurn", Vocabulary: "CardHistory")])))],
        new Ir.Draw(You, 1));
}
