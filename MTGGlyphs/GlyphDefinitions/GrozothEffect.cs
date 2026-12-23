namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Grozoth, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Grozoth</exampledoc>
/// <examplecapture>you may search your library for any number of cards that have mana value 9, reveal them, put them into your hand, then shuffle</examplecapture>
[Dependent]
public class GrozothEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may search your library for any number of cards that have mana value 9, reveal them, put them into your hand, then shuffle"];

    public Ir.IrNode Means => new Ir.SearchLibrary(
        You,
        "Library",
        [
            new Ir.ObjectSelector(
                Ir.Quantifier.Count,
                new(
                    [Ir.ObjectKind.Card],
                    With: [new Ir.CharacteristicBound(["ManaValue"], 9, Ir.Comparison.Equal)],
                    Zone: new("Library")),
                new Ir.Special("AnyNumber"))],
        true,
        new Ir.ChangeZone(
            new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
            new("Hand", You)),
        new Ir.Shuffle(You),
        true);
}
