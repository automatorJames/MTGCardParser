namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Durnan of the Yawning Portal, held whole with what it means.</summary>
/// <exampledoc>Durnan of the Yawning Portal</exampledoc>
[WholeLine]
public class DurnanOfTheYawningPortalLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever durnan attacks, look at the top four cards of your library. you may exile a creature card from among them. put the rest on the bottom of your library in any order. for as long as that card remains exiled, you may cast it. that spell has undaunted. (it costs {1} less to cast for each opponent"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    4)),
            new Ir.Optional(
                new Ir.Exile(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Creature],
                            With: [
                                new Ir.Related(
                                    Ir.Relation.Among,
                                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])))]),
                        1,
                        Binding: "#1")),
                You),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card], [LeftoverCards.TheRest])),
                new("Library", You, "Bottom", "AnyOrder")),
            new Ir.PlayCard(
                You,
                new Ir.Reference("#1", "it"),
                ByPaying: new Ir.PayManaCostOf(new Ir.Reference("#1", "its"), ["{1}"]),
                Duration: new Ir.While(new Ir.Did(new Ir.Remains(new Ir.Reference("#1", "it"), "Exiled"))))));
}
