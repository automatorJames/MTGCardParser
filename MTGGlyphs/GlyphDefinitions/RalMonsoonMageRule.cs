namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Ral, Monsoon Mage // Ral, Leyline Prodigy, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Ral, Monsoon Mage // Ral, Leyline Prodigy</exampledoc>
/// <examplecapture>draw a card if you control a blue permanent other than ral</examplecapture>
[TokenizationOrder(-9)]
public class RalMonsoonMageRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["draw a card if you control a blue permanent other than ral"];
}
