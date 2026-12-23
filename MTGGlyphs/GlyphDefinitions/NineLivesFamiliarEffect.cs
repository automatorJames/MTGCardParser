namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Nine-Lives Familiar, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Nine-Lives Familiar</exampledoc>
/// <examplecapture>if it had a revival counter on it, return it to the battlefield with one fewer revival counter on it at the beginning of the next end step</examplecapture>
[Dependent]
public class NineLivesFamiliarEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if it had a revival counter on it, return it to the battlefield with one fewer revival counter on it at the beginning of the next end step"];

    // If it had a revival counter, return it at the next end step with one fewer (counted as it last was).
    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.HasCountersCondition(ThisCard, new("revival", 1), Tense: "Had"),
        new Ir.Delayed(
            new Ir.PhaseEvent(new("EndStep", "Beginning", Player(Ir.PlayerKind.ThatPlayer), true)),
            new Ir.ChangeZone(
                ThisCard,
                new("Battlefield"),
                With: [
                    new Ir.PutCounters(
                        null,
                        new(
                            "revival",
                            new Ir.Arithmetic(
                                new Ir.CountOf(
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new(
                                            [Ir.ObjectKind.Counter],
                                            [new("revival", Vocabulary: "CounterKind")],
                                            With: [new Ir.Related(Ir.Relation.On, ThisCard)]))),
                                "Minus",
                                1)))])));
}
