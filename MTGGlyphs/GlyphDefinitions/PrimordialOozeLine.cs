namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Primordial Ooze, held whole with what it means.</summary>
/// <exampledoc>Primordial Ooze</exampledoc>
[WholeLine]
public class PrimordialOozeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, put a +1/+1 counter on this creature. then you may pay {x}, where x is the number of +1/+1 counters on it. if you don't, tap this creature and it deals x damage to you"];

    // Correction: x (the number of +1/+1 counters on it) is defined for the rest of the ability, so the damage dealt when the payment isn't made is x, not 0.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        Steps(
            new Ir.PutCounters(ThisCard, new("+1/+1", 1)),
            new Ir.LetVariable(
                Steps(
                    new Ir.Optional(new Ir.PayCost(new Ir.PayMana(["{x}"]), You), You),
                    new Ir.Conditional(
                        new Ir.OutcomeCondition(You, "DidNot"),
                        Steps(new Ir.Tap(ThisCard), new Ir.DealDamage(ThisCard, [new(new Ir.Variable("X"), You)])))),
                "X",
                new Ir.CountOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Counter],
                            [new("+1/+1", Vocabulary: "CounterKind")],
                            With: [new Ir.Related(Ir.Relation.On, ThisCard)]))))));
}
