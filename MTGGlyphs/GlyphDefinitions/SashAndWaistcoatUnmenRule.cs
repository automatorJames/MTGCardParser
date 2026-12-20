namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Sash and Waistcoat, Unmen, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Sash and Waistcoat, Unmen</exampledoc>
/// <examplecapture>whenever a face-down creature attacks one of your opponents, it can't be blocked this combat</examplecapture>
[TokenizationOrder(-1)]
public class SashAndWaistcoatUnmenRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a face-down creature attacks one of your opponents, it can't be blocked this combat"];
}
