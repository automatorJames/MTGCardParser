namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Fractured Powerstone, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Fractured Powerstone</exampledoc>
/// <examplecapture>{t}: roll the planar die</examplecapture>
[Fallback]
public class FracturedPowerstoneRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: roll the planar die"];
}
