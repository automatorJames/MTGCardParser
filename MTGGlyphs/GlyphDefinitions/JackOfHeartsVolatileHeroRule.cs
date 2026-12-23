namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Jack of Hearts, Volatile Hero, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Jack of Hearts, Volatile Hero</exampledoc>
/// <examplecapture>when jack of hearts dies, he deals damage equal to his power to each creature</examplecapture>
[TokenizationOrder(-9)]
public class JackOfHeartsVolatileHeroRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when jack of hearts dies, he deals damage equal to his power to each creature"];
}
