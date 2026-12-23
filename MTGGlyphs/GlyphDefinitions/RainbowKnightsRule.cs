namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Rainbow Knights, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Rainbow Knights</exampledoc>
/// <examplecapture>{1}: first strike until end of turn</examplecapture>
[TokenizationOrder(-9)]
public class RainbowKnightsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{1}: first strike until end of turn"];
}
