namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Vault 13: Dweller's Journey, held whole with what it means.</summary>
/// <exampledoc>Vault 13: Dweller's Journey</exampledoc>
[WholeLine]
public class Vault13DwellersJourneyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["iii — return two cards exiled with this saga to the battlefield under their owners' control and put the rest on the bottom of their owners' libraries"];

    public Ir.IrNode Means => new Ir.ChapterAbility(
        [3],
        Steps(
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)]),
                    2),
                new("Battlefield"),
                UnderControlOf: new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "their"))),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)])),
                new("Library", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "their")), "Bottom"))));
}
