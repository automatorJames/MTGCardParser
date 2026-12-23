namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Jolene, the Plunder Queen, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Jolene, the Plunder Queen</exampledoc>
/// <examplecapture>whenever a player attacks one or more of your opponents, that attacking player creates a treasure token</examplecapture>
[TokenizationOrder(-9)]
public class JoleneThePlunderQueenRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a player attacks one or more of your opponents, that attacking player creates a treasure token"];
}
