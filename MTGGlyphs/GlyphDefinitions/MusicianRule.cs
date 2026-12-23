namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Musician, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Musician</exampledoc>
/// <examplecapture>if it doesn't have "at the beginning of your upkeep, destroy this creature unless you pay {1} for each music counter on it," it gains that ability</examplecapture>
[Fallback]
public class MusicianRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if it doesn't have \"at the beginning of your upkeep, destroy this creature unless you pay {1} for each music counter on it,\" it gains that ability"];

    // The grant is conditional on the target not already having the same ability (HasAbility, Negated); the granted ability lasts indefinitely.
    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.HasAbility(
            new Ir.Reference("#1", "it"),
            new Ir.TriggeredAbility(
                new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
                new Ir.UnlessPaid(
                    new Ir.Destroy(ThisCard),
                    new(
                        new Ir.PayMana(["{1}"]),
                        PerEach: new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [Ir.ObjectKind.Counter],
                                    [new("music", Vocabulary: "CounterKind")],
                                    With: [new Ir.Related(Ir.Relation.On, ThisCard)])))))),
            true),
        new Ir.GrantAbility(
            new Ir.Reference("#1", "it"),
            new Ir.TriggeredAbility(
                new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
                new Ir.UnlessPaid(
                    new Ir.Destroy(ThisCard),
                    new(
                        new Ir.PayMana(["{1}"]),
                        PerEach: new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [Ir.ObjectKind.Counter],
                                    [new("music", Vocabulary: "CounterKind")],
                                    With: [new Ir.Related(Ir.Relation.On, ThisCard)]))))))));
}
