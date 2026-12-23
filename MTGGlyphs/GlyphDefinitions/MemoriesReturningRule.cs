namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Memories Returning, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Memories Returning</exampledoc>
[Fallback]
public class MemoriesReturningRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["they put one on the bottom of your library"];
}
