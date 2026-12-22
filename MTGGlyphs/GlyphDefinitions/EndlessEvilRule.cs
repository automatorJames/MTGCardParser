namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Endless Evil, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Endless Evil</exampledoc>
/// <examplecapture>at the beginning of your upkeep, create a token that's a copy of enchanted creature, except the token is 1/1</examplecapture>
[TokenizationOrder(-1)]
public class EndlessEvilRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, create a token that's a copy of enchanted creature, except the token is 1/1"];

    public string Reads => "at the beginning of your upkeep, create a token that's a copy of enchanted creature, except it's 1/1";
}
