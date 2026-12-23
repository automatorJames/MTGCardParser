namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Thraben Exorcism, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Thraben Exorcism</exampledoc>
[Fallback]
public class ThrabenExorcismRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile target spirit, creature with disturb, or enchantment"];
}
