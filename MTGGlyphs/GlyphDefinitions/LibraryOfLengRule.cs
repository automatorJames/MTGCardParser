namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Library of Leng, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Library of Leng</exampledoc>
/// <examplecapture>if an effect causes you to discard a card, discard it, but you may put it on top of your library instead of into your graveyard</examplecapture>
[Fallback]
public class LibraryOfLengRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if an effect causes you to discard a card, discard it, but you may put it on top of your library instead of into your graveyard"];

    // Read as the card is discarded (Game.Discard, DiscardedToLibraryByAnEffect): any effect's discard, not a cost's; the card is still discarded.
    public Ir.IrNode Means => new Ir.EffectLine(
        new Ir.Conditional(
            new Ir.Happened(
                new Ir.ObjectEvent(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card])),
                    ["Discarded"],
                    By: "Effect"),
                null),
            new Ir.Optional(new Ir.Instead(new Ir.ChangeZone(new Ir.Reference(null, "it"), new("Library", You, "Top"))), You)));
}
