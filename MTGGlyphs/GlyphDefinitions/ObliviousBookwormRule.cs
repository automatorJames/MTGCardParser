namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Oblivious Bookworm, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Oblivious Bookworm</exampledoc>
/// <examplecapture>if you do, discard a card unless a permanent entered the battlefield face down under your control this turn or you turned a permanent face up this turn</examplecapture>
[Fallback]
public class ObliviousBookwormRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you do, discard a card unless a permanent entered the battlefield face down under your control this turn or you turned a permanent face up this turn"];

    // At your end step, you may draw a card; if you do, discard a card unless a permanent entered face down under your control or you turned a permanent face up this turn.
    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.Did(null),
        new Ir.Conditional(
            new Ir.Not(new Ir.Happened(new Ir.NamedEvent("PermanentEnteredFaceDownOrTurnedFaceUpThisTurn"), "ThisTurn")),
            new Ir.Discard(You, 1)));
}
