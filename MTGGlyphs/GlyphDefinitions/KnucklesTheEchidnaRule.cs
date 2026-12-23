namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Knuckles the Echidna, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Knuckles the Echidna</exampledoc>
/// <examplecapture>treasure hunter — at the beginning of your upkeep, if you control thirty or more artifacts, you win the game</examplecapture>
[TokenizationOrder(-9)]
public class KnucklesTheEchidnaRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["treasure hunter — at the beginning of your upkeep, if you control thirty or more artifacts, you win the game"];
}
