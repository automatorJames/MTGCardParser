namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Lily Bowen, Raging Grandma, held whole with what it means.</summary>
/// <exampledoc>Lily Bowen, Raging Grandma</exampledoc>
[WholeLine]
public class LilyBowenRagingGrandmaLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, double the number of +1/+1 counters on lily bowen if its power is 16 or less. otherwise, remove all but one +1/+1 counter from it, then you gain 1 life for each +1/+1 counter removed this way"];

    // Primordial Hydra's doubling while its power is 16 or less, else all but one +1/+1 counter removed and Vish Kal's removed-this-way count as life.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        new Ir.Conditional(
            new Ir.CompareCount(new Ir.CharacteristicOf(ThisCard, "Power"), Ir.Comparison.LessOrEqual, 16),
            new Ir.DoubleCounters("+1/+1", ThisCard),
            Steps(
                new Ir.RemoveCounters(
                    ThisCard,
                    new(
                        "+1/+1",
                        new Ir.Arithmetic(
                            new Ir.CountOf(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new(
                                        [Ir.ObjectKind.Counter],
                                        [new("+1/+1", Vocabulary: "CounterKind")],
                                        With: [new Ir.Related(Ir.Relation.On, ThisCard)]))),
                            "Minus",
                            1))),
                new Ir.GainLife(
                    You,
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Counter],
                                [new("+1/+1", Vocabulary: "CounterKind"), Ir.AffectedThisWay.RemovedThisWay])))))));
}
