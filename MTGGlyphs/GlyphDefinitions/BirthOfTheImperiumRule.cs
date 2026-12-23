namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Birth of the Imperium, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Birth of the Imperium</exampledoc>
/// <examplecapture>iii — draw two cards for each opponent who controls fewer creatures than you</examplecapture>
[TokenizationOrder(-9)]
public class BirthOfTheImperiumRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["iii — draw two cards for each opponent who controls fewer creatures than you"];
}
