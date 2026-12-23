namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Nuclear Fallout, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Nuclear Fallout</exampledoc>
/// <examplecapture>each creature gets twice -x/-x until end of turn</examplecapture>
[TokenizationOrder(-9)]
public class NuclearFalloutRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each creature gets twice -x/-x until end of turn"];

    public string Reads => "all creatures get -x/-x until end of turn. all creatures get -x/-x until end of turn";
}
