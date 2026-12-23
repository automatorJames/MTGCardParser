namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Supper for Spiders, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Supper for Spiders</exampledoc>
[Fallback]
public class SupperForSpidersRule3 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["(they lose all other types and subtypes"];
}
