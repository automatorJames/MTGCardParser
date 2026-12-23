namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Niv-Mizzet, Ghost Counsel, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Niv-Mizzet, Ghost Counsel</exampledoc>
/// <examplecapture>whenever you gain life, you may pay that much life</examplecapture>
[TokenizationOrder(-9)]
public class NivMizzetGhostCounselRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you gain life, you may pay that much life"];
}
