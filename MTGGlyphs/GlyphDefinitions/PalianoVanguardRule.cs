namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Paliano Vanguard, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Paliano Vanguard</exampledoc>
/// <examplecapture>as you draft a creature card, you may reveal it, note its creature types, then turn this card face down</examplecapture>
[TokenizationOrder(-9)]
public class PalianoVanguardRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as you draft a creature card, you may reveal it, note its creature types, then turn this card face down"];
}
