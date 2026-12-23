namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of U.S.Agent, John Walker, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>U.S.Agent, John Walker</exampledoc>
[Fallback]
public class USAgentJohnWalkerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when u"];
}
