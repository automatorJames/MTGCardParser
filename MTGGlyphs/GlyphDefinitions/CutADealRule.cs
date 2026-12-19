namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Cut a Deal, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Cut a Deal</exampledoc>
/// <examplecapture>each opponent draws a card, then you draw a card for each opponent who drew a card this way</examplecapture>
[TokenizationOrder(-1)]
public class CutADealRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each opponent draws a card, then you draw a card for each opponent who drew a card this way"];
}
