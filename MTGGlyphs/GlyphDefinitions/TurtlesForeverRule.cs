namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Turtles Forever, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Turtles Forever</exampledoc>
[Fallback]
public class TurtlesForeverRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["search your library and/or outside the game for exactly four legendary creature cards you own with different names, then reveal those cards"];

    // Four legendary creature cards with different names from the library and outside the game, revealed.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.SearchLibrary(
            You,
            "LibraryAndOrOutsideTheGame",
            [
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([CardType.Creature], [Supertype.Legendary], With: [new Ir.Distinct("Name")], Zone: new("Library")),
                    4)],
            Ending: new Ir.Reveal(You, new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])))));
}
