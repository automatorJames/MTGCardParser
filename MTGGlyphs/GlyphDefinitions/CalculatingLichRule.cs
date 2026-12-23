namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Calculating Lich, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Calculating Lich</exampledoc>
/// <examplecapture>whenever a creature attacks one of your opponents, that player loses 1 life</examplecapture>
[TokenizationOrder(-9)]
public class CalculatingLichRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature attacks one of your opponents, that player loses 1 life"];
}
