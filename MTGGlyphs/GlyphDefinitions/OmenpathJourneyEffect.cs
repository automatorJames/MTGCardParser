namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Omenpath Journey, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Omenpath Journey</exampledoc>
[Dependent]
public class OmenpathJourneyEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["search your library for up to five land cards that have different names, exile them, then shuffle"];

    public Ir.IrNode Means => new Ir.SearchLibrary(
        You,
        "Library",
        [
            new Ir.ObjectSelector(
                Ir.Quantifier.Count,
                new([Ir.ObjectKind.Card], [CardType.Land], With: [new Ir.Distinct("Name")], Zone: new("Library")),
                5,
                true)],
        Placement: new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found]))),
        Ending: new Ir.Shuffle(You));
}
