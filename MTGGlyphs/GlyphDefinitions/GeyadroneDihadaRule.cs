namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Geyadrone Dihada, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Geyadrone Dihada</exampledoc>
/// <examplecapture>[−7]: gain control of each permanent with a corruption counter on it</examplecapture>
[TokenizationOrder(-1)]
public class GeyadroneDihadaRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[−7]: gain control of each permanent with a corruption counter on it"];
}
