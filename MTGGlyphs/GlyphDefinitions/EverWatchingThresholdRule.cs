namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Ever-Watching Threshold, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Ever-Watching Threshold</exampledoc>
/// <examplecapture>whenever an opponent attacks, if they attacked you and/or a planeswalker you control, draw a card</examplecapture>
[TokenizationOrder(-9)]
public class EverWatchingThresholdRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an opponent attacks, if they attacked you and/or a planeswalker you control, draw a card"];
}
