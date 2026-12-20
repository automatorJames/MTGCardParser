namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Casey &amp; Raph, Hotheads, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Casey &amp; Raph, Hotheads</exampledoc>
/// <examplecapture>when casey &amp; raph enter, choose one or both</examplecapture>
[TokenizationOrder(-1)]
public class CaseyRaphHotheadsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when casey & raph enter, choose one or both"];
}
