namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Death in Heaven, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Death in Heaven</exampledoc>
/// <examplecapture>i, ii — target player mills two cards, then exiles their graveyard</examplecapture>
[TokenizationOrder(-1)]
public class DeathInHeavenRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["i, ii — target player mills two cards, then exiles their graveyard"];

    public string Reads => "i, ii — target player mills two cards, then exiles all cards from their graveyard";
}
