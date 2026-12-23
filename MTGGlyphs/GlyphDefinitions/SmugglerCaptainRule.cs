namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Smuggler Captain, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Smuggler Captain</exampledoc>
/// <examplecapture>as you draft a card, you may reveal it, note its name, then turn this card face down</examplecapture>
[TokenizationOrder(-9)]
public class SmugglerCaptainRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as you draft a card, you may reveal it, note its name, then turn this card face down"];
}
