namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Reclaim the Wastes, held whole with what it means.</summary>
/// <exampledoc>Reclaim the Wastes</exampledoc>
[WholeLine]
public class ReclaimTheWastesLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["search your library for a basic land card, reveal it, put it into your hand, then shuffle. if this spell was kicked, search your library for two basic land cards instead of one"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Conditional(
            new Ir.WasCastWith(ThisCard, "Kicked"),
            new Ir.SearchLibrary(
                You,
                "Library",
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Supertype.Basic, CardType.Land], Zone: new("Library")),
                        2)],
                true,
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                    new("Hand", You)),
                new Ir.Shuffle(You)),
            new Ir.SearchLibrary(
                You,
                "Library",
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Supertype.Basic, CardType.Land], Zone: new("Library")),
                        1)],
                true,
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                    new("Hand", You)),
                new Ir.Shuffle(You))));
}
