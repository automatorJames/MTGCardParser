namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Rootweaver Druid, held whole with what it means.</summary>
/// <exampledoc>Rootweaver Druid</exampledoc>
[WholeLine]
public class RootweaverDruidLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, each opponent may search their library for up to three basic land cards. they each put one of those cards onto the battlefield tapped under your control and the rest onto the battlefield tapped under their control. then each player who searched their library this way shuffles"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.SearchLibrary(
            Player(Ir.PlayerKind.EachOpponent),
            "Library",
            [new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Land], [Supertype.Basic], Zone: new("Library")), 3, true)],
            Placement: Steps(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [
                                new Ir.Related(Ir.Relation.Among, new Ir.Reference(null, "them")),
                                new Ir.ChosenBy(Player(Ir.PlayerKind.ThatPlayer))]),
                        1),
                    new("Battlefield"),
                    true,
                    Player(Ir.PlayerKind.AnyOpponent)),
                new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])), new("Battlefield"), true)),
            Ending: new Ir.Shuffle(),
            Optional: true));
}
