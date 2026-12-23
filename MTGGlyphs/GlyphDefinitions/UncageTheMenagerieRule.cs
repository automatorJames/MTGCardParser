namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Uncage the Menagerie, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Uncage the Menagerie</exampledoc>
/// <examplecapture>search your library for up to x creature cards with different names that each have mana value x, reveal them, put them into your hand, then shuffle</examplecapture>
[Fallback]
public class UncageTheMenagerieRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["search your library for up to x creature cards with different names that each have mana value x, reveal them, put them into your hand, then shuffle"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.SearchLibrary(
            You,
            "Library",
            [
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [CardType.Creature],
                        With: [
                            new Ir.Distinct("Name"),
                            new Ir.CharacteristicBound(["ManaValue"], new Ir.Variable("X"), Ir.Comparison.Equal)],
                        Zone: new("Library")),
                    new Ir.Variable("X"),
                    true)],
            true,
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                new("Hand")),
            new Ir.Shuffle()));
}
