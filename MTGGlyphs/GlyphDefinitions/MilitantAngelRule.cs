namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Militant Angel, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Militant Angel</exampledoc>
/// <examplecapture>when this creature enters, create a number of 2/2 white knight creature tokens with vigilance equal to the number of opponents you attacked this turn</examplecapture>
[TokenizationOrder(-9)]
public class MilitantAngelRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, create a number of 2/2 white knight creature tokens with vigilance equal to the number of opponents you attacked this turn"];
}
