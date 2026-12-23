namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Intuition, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Intuition</exampledoc>
[Fallback]
public class IntuitionRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target opponent chooses one"];
}
