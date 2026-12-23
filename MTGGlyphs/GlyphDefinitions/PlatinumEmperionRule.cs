namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Platinum Emperion, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Platinum Emperion</exampledoc>
[Fallback]
public class PlatinumEmperionRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["your life total can't change"];
}
