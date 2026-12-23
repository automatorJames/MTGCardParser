namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Esoteric Duplicator, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Esoteric Duplicator</exampledoc>
[Fallback]
public class EsotericDuplicatorRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you sacrifice this artifact or another artifact, you may pay {2}"];
}
