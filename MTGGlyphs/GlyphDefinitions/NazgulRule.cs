namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Nazgûl, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Nazgûl</exampledoc>
/// <examplecapture>a deck can have up to nine cards named {this}</examplecapture>
[TokenizationOrder(-1)]
public class NazgulRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["a deck can have up to nine cards named", Nib.This];
}
