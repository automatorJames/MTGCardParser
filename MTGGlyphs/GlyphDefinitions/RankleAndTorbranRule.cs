namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Rankle and Torbran, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Rankle and Torbran</exampledoc>
[Fallback]
public class RankleAndTorbranRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• if a source would deal damage to a player or battle this turn, it deals that much damage plus 2 instead"];

    public Ir.IrNode Means => new Ir.Mode(
        new Ir.Replacement(
            new Ir.WouldHappen(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Source]), Binding: "#1"),
                new Ir.DealDamage(
                    new Ir.Reference("#1", "it"),
                    [
                        new(
                            null,
                            new Ir.Union(
                                [
                                    Player(Ir.PlayerKind.AnyPlayer),
                                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Battle]))],
                                Ir.Connective.Or))])),
            new Ir.DealDamage(
                new Ir.Reference("#1", "it"),
                [new(new Ir.Adjusted(new Ir.Special("ThatMuch"), Adjustment: 2), null)]),
            new Ir.ThisTurn()));
}
