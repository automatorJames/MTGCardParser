namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Acererak the Archlich, held whole with what it means.</summary>
/// <exampledoc>Acererak the Archlich</exampledoc>
[WholeLine]
public class AcererakTheArchlichLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when acererak enters, if you haven't completed tomb of annihilation, return acererak to its owner's hand and venture into the dungeon"];

    // Dungeon completion as a named event.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.ChangeZone(ThisCard, new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "its")))),
            new Ir.KeywordAction([new("Venture")])),
        new Ir.Not(new Ir.Happened(new Ir.NamedEvent("CompletedTombOfAnnihilation"), "ThisGame")));
}
