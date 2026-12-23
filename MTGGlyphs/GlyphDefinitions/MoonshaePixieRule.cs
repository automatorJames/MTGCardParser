namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Moonshae Pixie // Pixie Dust, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Moonshae Pixie // Pixie Dust</exampledoc>
/// <examplecapture>when this creature enters, draw cards equal to the number of opponents who were dealt combat damage this turn</examplecapture>
[TokenizationOrder(-9)]
public class MoonshaePixieRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, draw cards equal to the number of opponents who were dealt combat damage this turn"];
}
