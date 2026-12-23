namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Hellkite Hatchling, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Hellkite Hatchling</exampledoc>
[Fallback]
public class HellkiteHatchlingRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this creature has flying and trample if it devoured a creature"];
}
