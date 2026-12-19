namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Ancient Excavation, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Ancient Excavation</exampledoc>
/// <examplecapture>draw cards equal to the number of cards in your hand, then discard a card for each card drawn this way</examplecapture>
[TokenizationOrder(-1)]
public class AncientExcavationRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["draw cards equal to the number of cards in your hand, then discard a card for each card drawn this way"];
}
