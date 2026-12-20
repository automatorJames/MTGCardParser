namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Robe of the Archmagi, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Robe of the Archmagi</exampledoc>
/// <examplecapture>equip shaman, warlock, or wizard {1}</examplecapture>
[TokenizationOrder(-1)]
public class RobeOfTheArchmagiRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["equip shaman, warlock, or wizard {1}"];
}
