namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Puca's Covenant, held whole with what it means.</summary>
/// <exampledoc>Puca's Covenant</exampledoc>
[Fallback]
public class PucasCovenantRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature you control with a counter on it dies, you may return another target permanent card with mana value less than or equal to the number of counters on that creature from your graveyard to your hand"];

    // Counters as it last was; once each turn.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl), Binding: "#1"),
            ["Dies"]),
        new Ir.Optional(
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new(
                        [Ir.ObjectKind.Card],
                        [CardType.Permanent],
                        With: [
                            new Ir.Related(Ir.Relation.OtherThan, new Ir.Reference("#1", "it")),
                            new Ir.CharacteristicBound(
                                ["ManaValue"],
                                new Ir.CountOf(
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new(
                                            [Ir.ObjectKind.Counter],
                                            With: [new Ir.Related(Ir.Relation.On, new Ir.Reference("#1", "it"))]))),
                                Ir.Comparison.LessOrEqual)],
                        Zone: new("Graveyard", You))),
                new("Hand", You)),
            You),
        new Ir.HasCountersCondition(new Ir.Reference("#1", "it"), new(null, 1), Tense: "Had"));
}
