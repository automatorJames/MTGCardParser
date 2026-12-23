namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Keeper of the Mind, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Keeper of the Mind</exampledoc>
[Dependent]
public class KeeperOfTheMindEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose target opponent who has at least two more cards in hand than you do as you activate this ability"];

    public Ir.IrNode Means => new Ir.ChooseEffect(
        You,
        From: [
            new Ir.PlayerSelector(
                Ir.PlayerKind.TargetOpponent,
                Binding: "#1",
                Where: new Ir.CompareCount(
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([Ir.ObjectKind.Card], Zone: new("Hand", new Ir.Reference(null, "who"))))),
                    Ir.Comparison.GreaterOrEqual,
                    new Ir.Arithmetic(
                        new Ir.CountOf(
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Hand", You)))),
                        "Plus",
                        2)))]);
}
