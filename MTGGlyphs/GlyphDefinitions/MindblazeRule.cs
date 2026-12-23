namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Mindblaze, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Mindblaze</exampledoc>
[Fallback]
public class MindblazeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target player reveals their library"];
}
