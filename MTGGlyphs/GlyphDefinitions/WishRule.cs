namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Wish, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Wish</exampledoc>
[Fallback]
public class WishRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may play a card you own from outside the game this turn"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Optional(
            new Ir.MayPlayFrom(
                You,
                [
                    new(
                        "Play",
                        new Ir.ObjectSelector(Ir.Quantifier.Count, new([Ir.ObjectKind.Card], Controller: new(You, "Own")), 1))],
                new("OutsideTheGame", You),
                Duration: new Ir.ThisTurn()),
            You));
}
