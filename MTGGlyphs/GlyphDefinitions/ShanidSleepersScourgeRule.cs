namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Shanid, Sleepers' Scourge, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Shanid, Sleepers' Scourge</exampledoc>
/// <examplecapture>whenever you play a legendary land or cast a legendary spell, you draw a card and you lose 1 life</examplecapture>
[TokenizationOrder(-9)]
public class ShanidSleepersScourgeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you play a legendary land or cast a legendary spell, you draw a card and you lose 1 life"];

    public string Reads => "whenever you cast a legendary spell, you draw a card and you lose 1 life. whenever you play a legendary land, you draw a card and you lose 1 life";
}
