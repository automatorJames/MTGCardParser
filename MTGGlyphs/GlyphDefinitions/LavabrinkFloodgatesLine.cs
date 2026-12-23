namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Lavabrink Floodgates, held whole with what it means.</summary>
/// <exampledoc>Lavabrink Floodgates</exampledoc>
[WholeLine]
public class LavabrinkFloodgatesLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each player's upkeep, that player may put a doom counter on this artifact or remove a doom counter from it. then if it has three or more doom counters on it, sacrifice this artifact. when you do, it deals 6 damage to each creature"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", Player(Ir.PlayerKind.EachPlayer))),
        Steps(
            new Ir.Optional(
                new Ir.ChoiceOf(
                    [new Ir.PutCounters(ThisCard, new("doom", 1)), new Ir.RemoveCounters(ThisCard, new("doom", 1))],
                    Chooser: Player(Ir.PlayerKind.ThatPlayer)),
                Player(Ir.PlayerKind.ThatPlayer)),
            new Ir.Conditional(
                new Ir.CompareCount(
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Counter],
                                [new("doom", Vocabulary: "CounterKind")],
                                With: [new Ir.Related(Ir.Relation.On, ThisCard)]))),
                    Ir.Comparison.GreaterOrEqual,
                    3),
                Steps(
                    new Ir.Sacrifice(You, ThisCard),
                    new Ir.WhenDone(
                        You,
                        new Ir.DealDamage(ThisCard, [new(6, new Ir.ObjectSelector(Ir.Quantifier.Each, new([CardType.Creature])))]))))));
}
