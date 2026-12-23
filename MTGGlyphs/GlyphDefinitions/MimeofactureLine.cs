namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mimeofacture, held whole with what it means.</summary>
/// <exampledoc>Mimeofacture</exampledoc>
[WholeLine]
public class MimeofactureLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose target permanent an opponent controls. search that player's library for a card with the same name and put it onto the battlefield under your control. then that player shuffles"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new(
                            [Ir.ObjectKind.Permanent],
                            Controller: new(new Ir.PlayerSelector(Ir.PlayerKind.AnyOpponent, Binding: "#2"))),
                        Binding: "#1")]),
            new Ir.SearchLibrary(
                new Ir.Reference("#2", "that player"),
                "Library",
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [new Ir.SharesCharacteristic("Name", new Ir.Reference("#1", "that permanent"))],
                            Zone: new("Library")),
                        1)],
                Placement: new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                    new("Battlefield"),
                    UnderControlOf: You),
                Ending: new Ir.Shuffle(new Ir.Reference("#2", "that player")),
                By: You)));
}
