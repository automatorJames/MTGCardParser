namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Arzakon, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Arzakon</exampledoc>
/// <examplecapture>[−3]: create a black lotus token</examplecapture>
[TokenizationOrder(-1)]
public class ArzakonRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[−3]: create a black lotus token"];
}
