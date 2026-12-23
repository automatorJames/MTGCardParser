namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Avatar Kyoshi, Earthbender, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Avatar Kyoshi, Earthbender</exampledoc>
/// <examplecapture>during your turn, avatar kyoshi has hexproof</examplecapture>
[TokenizationOrder(-9)]
public class AvatarKyoshiEarthbenderRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["during your turn, avatar kyoshi has hexproof"];

    public string Reads => "during your turn, {this} has hexproof";
}
