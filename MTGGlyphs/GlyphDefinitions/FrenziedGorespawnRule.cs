namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Frenzied Gorespawn, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Frenzied Gorespawn</exampledoc>
/// <examplecapture>whenever one or more creatures attack one of your opponents, those creatures gain menace until end of turn</examplecapture>
[TokenizationOrder(-1)]
public class FrenziedGorespawnRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more creatures attack one of your opponents, those creatures gain menace until end of turn"];
}
