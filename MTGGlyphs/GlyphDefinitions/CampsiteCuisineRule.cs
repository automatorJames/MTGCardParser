namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Campsite Cuisine, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Campsite Cuisine</exampledoc>
/// <examplecapture>whenever this enchantment or a legendary creature you control enters, create a food token</examplecapture>
[TokenizationOrder(-9)]
public class CampsiteCuisineRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this enchantment or a legendary creature you control enters, create a food token"];

    public string Reads => "whenever this enchantment or another legendary creature you control enters, create a food token";
}
