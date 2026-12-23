namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Tallowisp, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Tallowisp</exampledoc>
/// <examplecapture>you may search your library for an aura card with enchant creature, reveal it, put it into your hand, then shuffle</examplecapture>
[Dependent]
public class TallowispEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may search your library for an aura card with enchant creature, reveal it, put it into your hand, then shuffle"];

    // 'with enchant creature' as a HasKeywords predicate.
    public Ir.IrNode Means => new Ir.SearchLibrary(
        You,
        "Library",
        [
            new Ir.ObjectSelector(
                Ir.Quantifier.Count,
                new(
                    [Ir.ObjectKind.Card],
                    [CreatureType.Aura],
                    With: [new Ir.HasKeywords(["Enchant creature"])],
                    Zone: new("Library")),
                1)],
        true,
        new Ir.ChangeZone(
            new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
            new("Hand")),
        new Ir.Shuffle(),
        true);
}
