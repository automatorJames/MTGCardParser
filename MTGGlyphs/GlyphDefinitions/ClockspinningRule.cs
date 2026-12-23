namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Clockspinning, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Clockspinning</exampledoc>
[Fallback]
public class ClockspinningRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose a counter on target permanent or suspended card"];
}
