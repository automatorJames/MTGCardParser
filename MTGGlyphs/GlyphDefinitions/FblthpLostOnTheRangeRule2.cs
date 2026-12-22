namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Fblthp, Lost on the Range, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Fblthp, Lost on the Range</exampledoc>
[TokenizationOrder(-1)]
public class FblthpLostOnTheRangeRule2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may plot nonland cards from the top of your library"];

    // Plotting from the top of your library, nonland cards.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.MayPlayFrom(
            You,
            [new("Plot", new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [Not(CardType.Land)])))],
            new("Library", You)));
}
