namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Cosima, God of the Voyage, held whole with what it means.</summary>
/// <exampledoc>Cosima, God of the Voyage // The Omenkeel</exampledoc>
[WholeLine]
public class CosimaGodOfTheVoyageLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, you may exile cosima. if you do, it gains \"whenever a land you control enters, if cosima is exiled, you may put a voyage counter on it. if you don't, return cosima to the battlefield with x +1/+1 counters on it and draw x cards, where x is the number of voyage counters on it"];

    // Exile it at upkeep; while exiled, each land you play may add a voyage counter, or bring it back with that many +1/+1 counters and draw that many.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        Steps(
            new Ir.Optional(new Ir.Exile(ThisCard), You),
            new Ir.Conditional(
                new Ir.IsInZone(ThisCard, new("Exile")),
                new Ir.Lasting(
                    new Ir.Delayed(
                        new Ir.ObjectEvent(
                            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Land], Controller: YouControl)),
                            ["EntersTheBattlefield"]),
                        new Ir.Conditional(
                            new Ir.IsInZone(ThisCard, new("Exile")),
                            Steps(
                                new Ir.Optional(new Ir.PutCounters(ThisCard, new("voyage", 1)), You),
                                new Ir.Conditional(
                                    new Ir.OutcomeCondition(You, "DidNot"),
                                    new Ir.LetVariable(
                                        Steps(
                                            new Ir.ChangeZone(
                                                ThisCard,
                                                new("Battlefield"),
                                                With: [new Ir.PutCounters(null, new("+1/+1", new Ir.Variable("X")))]),
                                            new Ir.Draw(You, new Ir.Variable("X"))),
                                        "X",
                                        new Ir.CountOf(
                                            new Ir.ObjectSelector(
                                                Ir.Quantifier.All,
                                                new(
                                                    [Ir.ObjectKind.Counter],
                                                    [new("voyage", Vocabulary: "CounterKind")],
                                                    With: [new Ir.Related(Ir.Relation.On, ThisCard)])))))))),
                    new Ir.UntilEvent(new Ir.ObjectEvent(ThisCard, ["LeavesExile"]))))));
}
