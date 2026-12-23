namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Fraying Line, held whole with what it means.</summary>
/// <exampledoc>Fraying Line</exampledoc>
[WholeLine]
public class FrayingLineLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each player's upkeep, that player may pay {2}. if they do, they put a rope counter on a creature they control. otherwise, exile this artifact and each creature without a rope counter on it, then remove all rope counters from all creatures"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", new Ir.PlayerSelector(Ir.PlayerKind.EachPlayer, Binding: "#1"))),
        Steps(
            new Ir.Optional(
                new Ir.PayCost(new Ir.PayMana(["{2}"]), new Ir.Reference("#1", "that player", "player")),
                new Ir.Reference("#1", "that player", "player")),
            new Ir.Conditional(
                new Ir.OutcomeCondition(new Ir.Reference("#1", "that player", "player"), "Did"),
                new Ir.PlayerDoes(
                    new Ir.Reference("#1", "that player", "player"),
                    new Ir.PutCounters(
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl)),
                        new("rope", 1))),
                Steps(
                    new Ir.Exile(
                        new Ir.Union(
                            [
                                ThisCard,
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new(
                                        [CardType.Creature],
                                        With: [
                                            new Ir.Satisfying(
                                                new Ir.HasCountersCondition(new Ir.Reference(null, "who"), new("rope", 1), true))]))])),
                    new Ir.RemoveCounters(
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature])),
                        new("rope", new Ir.Special("All")))))));
}
