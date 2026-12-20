namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Nuclear Fallout, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Nuclear Fallout</exampledoc>
/// <examplecapture>each creature gets twice -x/-x until end of turn</examplecapture>
[TokenizationOrder(-1)]
public class NuclearFalloutRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each creature gets twice -x/-x until end of turn"];
}
