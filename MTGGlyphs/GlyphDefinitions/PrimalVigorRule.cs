namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Primal Vigor, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Primal Vigor</exampledoc>
/// <examplecapture>if one or more tokens would be created, twice that many of those tokens are created instead</examplecapture>
[TokenizationOrder(-9)]
public class PrimalVigorRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if one or more tokens would be created, twice that many of those tokens are created instead"];

    public string Reads => "if one or more tokens would be created under a player's control, twice that many of those tokens are created instead";
}
