namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Curator of Destinies, held whole with what it means.</summary>
/// <exampledoc>Curator of Destinies</exampledoc>
[WholeLine]
public class CuratorOfDestiniesLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, look at the top five cards of your library and separate them into a face-down pile and a face-up pile. an opponent chooses one of those piles. put that pile into your hand and the other into your graveyard"];

    // The face-down/face-up distinction is not represented.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    5,
                    Binding: "#1")),
            new Ir.SeparateIntoPiles(new Ir.Reference("#1", "them"), 2, true, You),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([Ir.ObjectKind.Pile], With: [new Ir.ChosenBy(Player(Ir.PlayerKind.AnyOpponent))]),
                    1),
                new("Hand", You)),
            new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])), new("Graveyard", You))));
}
