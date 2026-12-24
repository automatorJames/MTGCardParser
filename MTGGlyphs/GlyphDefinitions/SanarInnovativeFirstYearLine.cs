namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sanar, Innovative First-Year, held whole with what it means.</summary>
/// <exampledoc>Sanar, Innovative First-Year</exampledoc>
[WholeLine]
public class SanarInnovativeFirstYearLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["vivid — at the beginning of your first main phase, reveal cards from the top of your library until you reveal x nonland cards, where x is the number of colors among permanents you control. for each of those colors, you may exile a card of that color from among the revealed cards. then shuffle. you may cast the exiled cards this turn"];

    // A revealed card of each of your colors exiled, castable this turn.
    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Vivid",
        new Ir.TriggeredAbility(
            new Ir.PhaseEvent(new("MainPhase", "Beginning", You)),
            Steps(
                new Ir.LetVariable(
                    new Ir.RevealUntil(
                        You,
                        "Reveal",
                        new("Library", You),
                        new Ir.PlayerAction(
                            You,
                            "Reveal",
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new([Ir.ObjectKind.Card], [Not(CardType.Land)]),
                                new Ir.Variable("X"),
                                Binding: "#all"))),
                    "X",
                    new Ir.DistinctCount(
                        "Colors",
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Permanent], Controller: YouControl), Binding: "#1"))),
                new Ir.Conditional(
                    new Ir.CompareCount(
                        new Ir.CountOf(
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Permanent], [ManaColor.White], YouControl))),
                        Ir.Comparison.GreaterOrEqual,
                        1),
                    new Ir.Optional(
                        new Ir.Exile(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(
                                    [Ir.ObjectKind.Card],
                                    [ManaColor.White],
                                    With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#all", "the revealed cards"))],
                                    Zone: new("Library", You)),
                                1)),
                        You)),
                new Ir.Conditional(
                    new Ir.CompareCount(
                        new Ir.CountOf(
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Permanent], [ManaColor.Blue], YouControl))),
                        Ir.Comparison.GreaterOrEqual,
                        1),
                    new Ir.Optional(
                        new Ir.Exile(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(
                                    [Ir.ObjectKind.Card],
                                    [ManaColor.Blue],
                                    With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#all", "the revealed cards"))],
                                    Zone: new("Library", You)),
                                1)),
                        You)),
                new Ir.Conditional(
                    new Ir.CompareCount(
                        new Ir.CountOf(
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Permanent], [ManaColor.Black], YouControl))),
                        Ir.Comparison.GreaterOrEqual,
                        1),
                    new Ir.Optional(
                        new Ir.Exile(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(
                                    [Ir.ObjectKind.Card],
                                    [ManaColor.Black],
                                    With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#all", "the revealed cards"))],
                                    Zone: new("Library", You)),
                                1)),
                        You)),
                new Ir.Conditional(
                    new Ir.CompareCount(
                        new Ir.CountOf(
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Permanent], [ManaColor.Red], YouControl))),
                        Ir.Comparison.GreaterOrEqual,
                        1),
                    new Ir.Optional(
                        new Ir.Exile(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(
                                    [Ir.ObjectKind.Card],
                                    [ManaColor.Red],
                                    With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#all", "the revealed cards"))],
                                    Zone: new("Library", You)),
                                1)),
                        You)),
                new Ir.Conditional(
                    new Ir.CompareCount(
                        new Ir.CountOf(
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Permanent], [ManaColor.Green], YouControl))),
                        Ir.Comparison.GreaterOrEqual,
                        1),
                    new Ir.Optional(
                        new Ir.Exile(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(
                                    [Ir.ObjectKind.Card],
                                    [ManaColor.Green],
                                    With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#all", "the revealed cards"))],
                                    Zone: new("Library", You)),
                                1)),
                        You)),
                new Ir.Shuffle(You),
                new Ir.Optional(
                    new Ir.PlayCard(
                        You,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard), new Ir.ActedOn(null, "Exiled")],
                                Zone: new("Exile"))),
                        Duration: new Ir.ThisTurn()),
                    You))));
}
