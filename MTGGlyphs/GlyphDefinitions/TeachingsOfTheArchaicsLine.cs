namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Teachings of the Archaics, held whole with what it means.</summary>
/// <exampledoc>Teachings of the Archaics</exampledoc>
[WholeLine]
public class TeachingsOfTheArchaicsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if an opponent has more cards in hand than you, draw two cards. draw three cards instead if an opponent has at least four more cards in hand than you"];

    // 'instead' as nested if/else, opponent hand size as AnyOpponent.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Conditional(
            new Ir.CompareCount(
                new Ir.CountOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([Ir.ObjectKind.Card], Zone: new("Hand", Player(Ir.PlayerKind.AnyOpponent))))),
                Ir.Comparison.GreaterOrEqual,
                new Ir.Arithmetic(
                    new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Hand", You)))),
                    "Plus",
                    4)),
            new Ir.Draw(You, 3),
            new Ir.Conditional(
                new Ir.CompareCount(
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([Ir.ObjectKind.Card], Zone: new("Hand", Player(Ir.PlayerKind.AnyOpponent))))),
                    Ir.Comparison.Greater,
                    new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Hand", You))))),
                new Ir.Draw(You, 2))));
}
