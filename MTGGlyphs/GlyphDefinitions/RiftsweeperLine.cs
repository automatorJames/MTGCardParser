namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Riftsweeper, held whole with what it means.</summary>
/// <exampledoc>Riftsweeper</exampledoc>
[WholeLine]
public class RiftsweeperLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, choose target face-up exiled card. its owner shuffles it into their library"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Card], [PermanentDesignation.FaceUp], Zone: new("Exile")),
                        Binding: "#1")]),
            new Ir.ShuffleInto(
                new Ir.Reference("#1", "it"),
                new("Library", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "its"))))));
}
