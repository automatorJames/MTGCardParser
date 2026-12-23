namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Wave of Vitriol, held whole with what it means.</summary>
/// <exampledoc>Wave of Vitriol</exampledoc>
[WholeLine]
public class WaveOfVitriolLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player sacrifices all artifacts, enchantments, and nonbasic lands they control. for each land sacrificed this way, its controller may search their library for a basic land card and put it onto the battlefield tapped. then each player who searched their library this way shuffles"];

    // As Krenko's Buzzcrusher.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Sacrifice(
                Player(Ir.PlayerKind.EachPlayer),
                new Ir.Union(
                    [
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Artifact])),
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Enchantment])),
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land], [Not(Supertype.Basic)]))])),
            new Ir.ForEachOf(
                new Ir.SearchLibrary(
                    new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference(null, "its")),
                    "Library",
                    [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new(Qualifiers: [Supertype.Basic, CardType.Land], Zone: new("Library")),
                            1)],
                    Placement: new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                        new("Battlefield"),
                        true,
                        Player(Ir.PlayerKind.OwnerOf)),
                    Ending: new Ir.Shuffle(),
                    Optional: true),
                new Ir.CountOf(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([CardType.Land], [Ir.AffectedThisWay.SacrificedThisWay]))))));
}
