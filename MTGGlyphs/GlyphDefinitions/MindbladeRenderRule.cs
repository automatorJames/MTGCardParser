namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Mindblade Render, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Mindblade Render</exampledoc>
/// <examplecapture>whenever your opponents are dealt combat damage, if any of that damage was dealt by a warrior, you draw a card and you lose 1 life</examplecapture>
[TokenizationOrder(-9)]
public class MindbladeRenderRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever your opponents are dealt combat damage, if any of that damage was dealt by a warrior, you draw a card and you lose 1 life"];
}
