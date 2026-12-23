namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Isildur's Fateful Strike, held whole with what it means.</summary>
/// <exampledoc>Isildur's Fateful Strike</exampledoc>
[WholeLine]
public class IsildursFatefulStrikeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["destroy target creature. if its controller has more than four cards in hand, they exile cards from their hand equal to the difference"];

    // The difference from four.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Destroy(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1")),
            new Ir.Conditional(
                new Ir.CompareCount(
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                Zone: new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "its")))))),
                    Ir.Comparison.Greater,
                    4),
                new Ir.PlayerDoes(
                    new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "its")),
                    new Ir.Exile(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([Ir.ObjectKind.Card], Zone: new("Hand", Player(Ir.PlayerKind.ThatPlayer))),
                            new Ir.Arithmetic(
                                new Ir.CountOf(
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new([Ir.ObjectKind.Card], Zone: new("Hand", Player(Ir.PlayerKind.ThatPlayer))))),
                                "Minus",
                                4)))))));
}
