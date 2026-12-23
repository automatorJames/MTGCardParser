namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Shaun &amp; Rebecca, Agents, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Shaun &amp; Rebecca, Agents</exampledoc>
/// <examplecapture>when shaun &amp; rebecca enters, search your graveyard, hand, and library for a card named the animus and put it onto the battlefield, then shuffle</examplecapture>
[TokenizationOrder(-9)]
public class ShaunRebeccaAgentsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when shaun & rebecca enters, search your graveyard, hand, and library for a card named the animus and put it onto the battlefield, then shuffle"];

    public string Reads => "when {this} enters, search your graveyard, hand, and/or library for a card named the animus, put it onto the battlefield, then shuffle";
}
