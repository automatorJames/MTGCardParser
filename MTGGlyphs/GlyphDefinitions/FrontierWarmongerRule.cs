namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Frontier Warmonger, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Frontier Warmonger</exampledoc>
/// <examplecapture>whenever one or more creatures attack one of your opponents or a planeswalker they control, those creatures gain menace until end of turn</examplecapture>
[TokenizationOrder(-9)]
public class FrontierWarmongerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more creatures attack one of your opponents or a planeswalker they control, those creatures gain menace until end of turn"];
}
