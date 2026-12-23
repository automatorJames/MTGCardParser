namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Corrosion, held whole with what it means.</summary>
/// <exampledoc>Corrosion</exampledoc>
[WholeLine]
public class CorrosionLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, put a rust counter on each artifact target opponent controls. then destroy each artifact with mana value less than or equal to the number of rust counters on it. artifacts destroyed this way can't be regenerated"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        Steps(
            new Ir.PutCounters(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Each,
                    new([CardType.Artifact], Controller: new(new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"))),
                    Binding: "#2"),
                new("rust", 1)),
            new Ir.Destroy(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Each,
                    new(
                        [CardType.Artifact],
                        With: [
                            new Ir.CharacteristicBound(
                                ["ManaValue"],
                                new Ir.CountOf(
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new(
                                            [Ir.ObjectKind.Counter],
                                            [new("rust", Vocabulary: "CounterKind")],
                                            With: [new Ir.Related(Ir.Relation.On, new Ir.Reference(null, "its"))]))),
                                Ir.Comparison.LessOrEqual)]),
                    Binding: "#3")),
            new Ir.CantBeRegenerated(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([CardType.Artifact], [Ir.AffectedThisWay.DestroyedThisWay])))));
}
