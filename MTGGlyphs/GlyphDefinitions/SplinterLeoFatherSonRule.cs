namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Splinter &amp; Leo, Father &amp; Son, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Splinter &amp; Leo, Father &amp; Son</exampledoc>
/// <examplecapture>when splinter &amp; leo enter, choose one or both</examplecapture>
[TokenizationOrder(-9)]
public class SplinterLeoFatherSonRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when splinter & leo enter, choose one or both"];
}
