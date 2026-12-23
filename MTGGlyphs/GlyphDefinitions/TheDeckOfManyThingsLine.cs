namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Deck of Many Things, held whole with what it means.</summary>
/// <exampledoc>The Deck of Many Things</exampledoc>
[WholeLine]
public class TheDeckOfManyThingsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{2}, {t}: roll a d20 and subtract the number of cards in your hand. if the result is 0 or less, discard your hand"];

    // A d20 less the cards in your hand; discard your hand at 0 or less.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{2}"]), new Ir.TapSelf()],
        Steps(
            new Ir.RollDice(
                You,
                1,
                20,
                Modifier: new Ir.Arithmetic(
                    0,
                    "Minus",
                    new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Hand", You)))))),
            new Ir.Conditional(
                new Ir.CompareCount(new Ir.Special("LastDieRoll"), Ir.Comparison.LessOrEqual, 0),
                new Ir.Discard(You, new Ir.Special("All")))));
}
