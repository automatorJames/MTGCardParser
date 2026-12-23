namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Palantír of Orthanc, held whole with what it means.</summary>
/// <exampledoc>Palantír of Orthanc</exampledoc>
[WholeLine]
public class PalantROfOrthancLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your end step, put an influence counter on ", Nib.This, " and scry 2. then target opponent may have you draw a card. if that player doesn't, you mill x cards, where x is the number of influence counters on ", Nib.This, ", and that player loses life equal to the total mana value of those cards"];

    // As Combustible Gearhulk's choice.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", You)),
        Steps(
            new Ir.PutCounters(ThisCard, new("influence", 1)),
            new Ir.KeywordAction([new("Scry", 2)]),
            new Ir.Optional(new Ir.Draw(You, 1), new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1")),
            new Ir.Conditional(
                new Ir.OutcomeCondition(new Ir.Reference("#1", "that player"), "DidNot"),
                Steps(
                    new Ir.Mill(
                        You,
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [Ir.ObjectKind.Counter],
                                    [new("influence", Vocabulary: "CounterKind")],
                                    With: [new Ir.Related(Ir.Relation.On, ThisCard)])))),
                    new Ir.LoseLife(
                        new Ir.Reference("#1", "that player"),
                        new Ir.TotalOf(new Ir.ObjectSelector(Ir.Quantifier.Those, new()), "ManaValue"))))));
}
