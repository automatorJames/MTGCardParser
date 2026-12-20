namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Norn's Decree, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Norn's Decree</exampledoc>
/// <examplecapture>whenever a player attacks, if one or more players being attacked are poisoned, the attacking player draws a card</examplecapture>
[TokenizationOrder(-1)]
public class NornsDecreeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a player attacks, if one or more players being attacked are poisoned, the attacking player draws a card"];
}
