namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Agent of Acquisitions, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Agent of Acquisitions</exampledoc>
/// <examplecapture>draft this card face up</examplecapture>
[TokenizationOrder(-9)]
public class AgentOfAcquisitionsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["draft this card face up"];
}
