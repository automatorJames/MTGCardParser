namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Genestealer Locus, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Genestealer Locus</exampledoc>
/// <examplecapture>whenever a creature attacks one of your opponents, it gets +0/+1 until end of turn</examplecapture>
[TokenizationOrder(-9)]
public class GenestealerLocusRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature attacks one of your opponents, it gets +0/+1 until end of turn"];
}
