namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Reyav, Master Smith, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Reyav, Master Smith</exampledoc>
/// <examplecapture>whenever a creature you control that's enchanted or equipped attacks, that creature gains double strike until end of turn</examplecapture>
[TokenizationOrder(-9)]
public class ReyavMasterSmithRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature you control that's enchanted or equipped attacks, that creature gains double strike until end of turn"];
}
