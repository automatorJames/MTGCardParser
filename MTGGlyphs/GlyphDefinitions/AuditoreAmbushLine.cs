namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Auditore Ambush, held whole with what it means.</summary>
/// <exampledoc>Auditore Ambush</exampledoc>
[WholeLine]
public class AuditoreAmbushLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• target player searches their library and/or graveyard for a card named ezio, blade of vengeance, reveals it, and puts it into their hand. if they search their library this way, they shuffle"];

    public Ir.IrNode Means => new Ir.Mode(
        Steps(
            new Ir.SearchLibrary(
                Player(Ir.PlayerKind.TargetPlayer),
                "LibraryAndOrGraveyard",
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(With: [new Ir.Named("ezio, blade of vengeance")], Zone: new("Library")),
                        1)]),
            new Ir.Reveal(You, new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card]))),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])),
                new("Hand", Player(Ir.PlayerKind.ThatPlayer))),
            new Ir.Conditional(
                new Ir.Happened(new Ir.PlayerAction(Player(Ir.PlayerKind.ThatPlayer), "SearchedLibrary"), "ThisWay"),
                new Ir.Shuffle(Player(Ir.PlayerKind.ThatPlayer)))));
}
