namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Robe of the Archmagi, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Robe of the Archmagi</exampledoc>
/// <examplecapture>equip shaman, warlock, or wizard {1}</examplecapture>
[TokenizationOrder(-9)]
public class RobeOfTheArchmagiRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["equip shaman, warlock, or wizard {1}"];

    public string Reads => "{1}: attach this equipment to target shaman, warlock, or wizard you control. activate only as a sorcery.";
}
