namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Captain Marvel, Shooting Star, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Captain Marvel, Shooting Star</exampledoc>
/// <examplecapture>whenever a creature other than captain marvel is exiled from the battlefield, you gain life equal to its power</examplecapture>
[TokenizationOrder(-9)]
public class CaptainMarvelShootingStarRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature other than captain marvel is exiled from the battlefield, you gain life equal to its power"];
}
