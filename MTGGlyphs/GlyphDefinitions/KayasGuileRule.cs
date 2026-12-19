namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Kaya's Guile, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Kaya's Guile</exampledoc>
/// <examplecapture>entwine {3} (choose all if you pay the entwine cost</examplecapture>
[TokenizationOrder(-1)]
public class KayasGuileRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["entwine {3} (choose all if you pay the entwine cost"];
}
