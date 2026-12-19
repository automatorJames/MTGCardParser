namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Ancient Cellarspawn, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Ancient Cellarspawn</exampledoc>
/// <examplecapture>each spell you cast that's a demon, horror, or nightmare costs {1} less to cast</examplecapture>
[TokenizationOrder(-1)]
public class AncientCellarspawnRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each spell you cast that's a demon, horror, or nightmare costs {1} less to cast"];
}
