namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Heidegger, Shinra Executive, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Heidegger, Shinra Executive</exampledoc>
/// <examplecapture>at the beginning of your end step, create a number of 1/1 white soldier creature tokens equal to the number of opponents who control more creatures than you</examplecapture>
[TokenizationOrder(-1)]
public class HeideggerShinraExecutiveRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your end step, create a number of 1/1 white soldier creature tokens equal to the number of opponents who control more creatures than you"];
}
