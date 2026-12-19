namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Gert and Old Lace, Runaways, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Gert and Old Lace, Runaways</exampledoc>
/// <examplecapture>when gert and old lace enter, you may discard a card</examplecapture>
[TokenizationOrder(-1)]
public class GertAndOldLaceRunawaysRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when gert and old lace enter, you may discard a card"];
}
