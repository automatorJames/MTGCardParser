namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Tales of the Ancestors, held whole with what it means.</summary>
/// <exampledoc>Tales of the Ancestors</exampledoc>
[Fallback]
public class TalesOfTheAncestorsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player with fewer cards in hand than the player with the most cards in hand draws cards equal to the difference"];

    // Whoever has fewer draws up to the other; the other draws none.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Draw(
                You,
                new Ir.Arithmetic(
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([Ir.ObjectKind.Card], Zone: new("Hand", Player(Ir.PlayerKind.AnyOpponent))))),
                    "Minus",
                    new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Hand", You)))))),
            new Ir.Draw(
                Player(Ir.PlayerKind.EachOpponent),
                new Ir.Arithmetic(
                    new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Hand", You)))),
                    "Minus",
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([Ir.ObjectKind.Card], Zone: new("Hand", Player(Ir.PlayerKind.AnyOpponent)))))))));
}
