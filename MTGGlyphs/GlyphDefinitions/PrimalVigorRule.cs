namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Primal Vigor, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Primal Vigor</exampledoc>
/// <examplecapture>if one or more tokens would be created, twice that many of those tokens are created instead</examplecapture>
[TokenizationOrder(-1)]
public class PrimalVigorRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if one or more tokens would be created, twice that many of those tokens are created instead"];
}
