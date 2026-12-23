namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Dathon and Picard at El-Adrel, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Dathon and Picard at El-Adrel</exampledoc>
/// <examplecapture>• shaka, when the walls fell — each opponent sacrifices a nontoken artifact or enchantment of their choice</examplecapture>
[TokenizationOrder(-9)]
public class DathonAndPicardAtElAdrelRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• shaka, when the walls fell — each opponent sacrifices a nontoken artifact or enchantment of their choice"];
}
