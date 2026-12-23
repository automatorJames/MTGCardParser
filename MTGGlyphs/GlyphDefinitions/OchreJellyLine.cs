namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ochre Jelly, held whole with what it means.</summary>
/// <exampledoc>Ochre Jelly</exampledoc>
[WholeLine]
public class OchreJellyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["split — when this creature dies, if it had two or more +1/+1 counters on it, create a token that's a copy of it at the beginning of the next end step. the token enters with half that many +1/+1 counters on it, rounded down"];

    // The dies trigger with its condition, then the delayed copy with half the counters it had, rounded down.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Dies"]),
        new Ir.Conditional(
            new Ir.HasCountersCondition(ThisCard, new("+1/+1", 2, Bound: "OrMore"), Tense: "Had"),
            new Ir.Delayed(
                new Ir.PhaseEvent(new("EndStep", "Beginning", Next: true)),
                new Ir.LetVariable(
                    new Ir.CreateTokens(
                        new Ir.TokenCopy(
                            ThisCard,
                            Exceptions: [new Ir.PutCounters(new Ir.Reference(null, "it"), new("+1/+1", new Ir.Variable("X")))]),
                        1),
                    "X",
                    new Ir.Scaled(
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [Ir.ObjectKind.Counter],
                                    [new("+1/+1", Vocabulary: "CounterKind")],
                                    With: [new Ir.Related(Ir.Relation.On, ThisCard)]))),
                        "Half",
                        "Down")))));
}
