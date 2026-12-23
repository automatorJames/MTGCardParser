namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Giant Albatross, held whole with what it means.</summary>
/// <exampledoc>Giant Albatross</exampledoc>
[WholeLine]
public class GiantAlbatrossLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature dies, you may pay {1}{u}. if you do, for each creature that dealt damage to this creature this turn, destroy that creature unless its controller pays 2 life. a creature destroyed this way can't be regenerated"];

    // The optional {1}{u}, then if paid, for each creature that dealt damage to it this turn (ForEachOf over DealtDamage with Other = Self), destroy that creature (can't be regenerated) unless its controller pays 2 life.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Dies"]),
        Steps(
            new Ir.Optional(new Ir.PayCost(new Ir.PayMana(["{1}", "{u}"]), You), You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                new Ir.ForEachOf(
                    new Ir.UnlessPaid(
                        new Ir.Destroy(new Ir.Reference("#3", "that creature", "creature"), "CantBeRegenerated"),
                        new(
                            new Ir.PayLife(2),
                            new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#3", "that creature", "creature")))),
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [CardType.Creature],
                                With: [
                                    new Ir.Satisfying(
                                        new Ir.Happened(new Ir.ObjectEvent(null, ["DealtDamage"], Other: ThisCard), "ThisTurn"))]),
                            Binding: "#3"))))));
}
