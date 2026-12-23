namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Long-Term Plans, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Long-Term Plans</exampledoc>
[Fallback]
public class LongTermPlansRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["search your library for a card, then shuffle and put that card third from the top"];

    // The shuffle happens before the card is placed third.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.SearchLibrary(
            You,
            "Library",
            [new Ir.ObjectSelector(Ir.Quantifier.Count, new([Ir.ObjectKind.Card], Zone: new("Library")), 1)],
            Placement: new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                new("Library", You, "Third")),
            Ending: new Ir.Shuffle(You)));
}
