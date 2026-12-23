namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Tom, Bert, and William, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Tom, Bert, and William</exampledoc>
[TokenizationOrder(-9)]
public class TomBertAndWilliamRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["they're an artifact"];
}
