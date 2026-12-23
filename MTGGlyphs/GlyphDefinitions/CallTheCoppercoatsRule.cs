namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Call the Coppercoats, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Call the Coppercoats</exampledoc>
/// <examplecapture>create x 1/1 white human soldier creature tokens, where x is the number of creatures those opponents control</examplecapture>
[TokenizationOrder(-9)]
public class CallTheCoppercoatsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["create x 1/1 white human soldier creature tokens, where x is the number of creatures those opponents control"];
}
