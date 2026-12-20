namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Shaun &amp; Rebecca, Agents, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Shaun &amp; Rebecca, Agents</exampledoc>
/// <examplecapture>when shaun &amp; rebecca enters, search your graveyard, hand, and library for a card named the animus and put it onto the battlefield, then shuffle</examplecapture>
[TokenizationOrder(-1)]
public class ShaunRebeccaAgentsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when shaun & rebecca enters, search your graveyard, hand, and library for a card named the animus and put it onto the battlefield, then shuffle"];
}
