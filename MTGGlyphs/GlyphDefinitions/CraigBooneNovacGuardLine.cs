namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Craig Boone, Novac Guard, held whole with what it means.</summary>
/// <exampledoc>Craig Boone, Novac Guard</exampledoc>
[WholeLine]
public class CraigBooneNovacGuardLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["one for my baby — whenever you attack with two or more creatures, put two quest counters on craig boone. when you do, craig boone deals damage equal to the number of quest counters on it to up to one target creature unless that creature's controller has craig boone deal that much damage to them"];

    // The controller may take the damage instead.
    public Ir.IrNode Means => new Ir.FlavorAbility(
        "one for my baby",
        new Ir.TriggeredAbility(
            new Ir.PlayerAction(
                You,
                "AttackedWith",
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([CardType.Creature]),
                    new Ir.Bound(2, Ir.Comparison.GreaterOrEqual),
                    Binding: "#1")),
            Steps(
                new Ir.PutCounters(ThisCard, new("quest", 2)),
                new Ir.WhenDone(
                    You,
                    new Ir.UnlessPaid(
                        new Ir.DealDamage(
                            ThisCard,
                            [
                                new(
                                    new Ir.CountOf(
                                        new Ir.ObjectSelector(
                                            Ir.Quantifier.All,
                                            new(
                                                [Ir.ObjectKind.Counter],
                                                [new("quest", Vocabulary: "CounterKind")],
                                                With: [new Ir.Related(Ir.Relation.On, ThisCard)]))),
                                    new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), 1, true, Binding: "#4"))]),
                        new(
                            new Ir.ActionCost(
                                new Ir.DealDamage(
                                    ThisCard,
                                    [
                                        new(
                                            new Ir.CountOf(
                                                new Ir.ObjectSelector(
                                                    Ir.Quantifier.All,
                                                    new(
                                                        [Ir.ObjectKind.Counter],
                                                        [new("quest", Vocabulary: "CounterKind")],
                                                        With: [new Ir.Related(Ir.Relation.On, ThisCard)]))),
                                            new Ir.Reference(null, "them"))])),
                            new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#4", "its"))))))));
}
