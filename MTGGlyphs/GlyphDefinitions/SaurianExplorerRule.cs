namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Saurian Explorer, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Saurian Explorer</exampledoc>
/// <examplecapture>{6}: create a tapped planet land token named new planet with "{t}: add one mana of any color</examplecapture>
[TokenizationOrder(-9)]
public class SaurianExplorerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{6}: create a tapped planet land token named new planet with \"{t}: add one mana of any color"];
}
