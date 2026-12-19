namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Dimir Strandcatcher, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Dimir Strandcatcher</exampledoc>
/// <examplecapture>whenever you attack, surveil x, where x is the number of opponents being attacked</examplecapture>
[TokenizationOrder(-1)]
public class DimirStrandcatcherRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you attack, surveil x, where x is the number of opponents being attacked"];
}
