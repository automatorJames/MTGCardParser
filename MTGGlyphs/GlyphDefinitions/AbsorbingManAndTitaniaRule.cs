namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Absorbing Man and Titania, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Absorbing Man and Titania</exampledoc>
/// <examplecapture>double all damage that creature sources you control would deal</examplecapture>
[TokenizationOrder(-1)]
public class AbsorbingManAndTitaniaRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["double all damage that creature sources you control would deal"];
}
