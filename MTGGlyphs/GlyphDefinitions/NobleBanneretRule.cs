namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Noble Banneret, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Noble Banneret</exampledoc>
/// <examplecapture>as you draft a creature card, you may reveal it, note its name, then turn this card face down</examplecapture>
[TokenizationOrder(-9)]
public class NobleBanneretRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as you draft a creature card, you may reveal it, note its name, then turn this card face down"];
}
