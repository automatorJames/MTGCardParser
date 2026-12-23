namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Priest of the Blessed Graf, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Priest of the Blessed Graf</exampledoc>
/// <examplecapture>at the beginning of your end step, create x 1/1 white spirit creature tokens with flying, where x is the number of opponents who control more lands than you</examplecapture>
[TokenizationOrder(-9)]
public class PriestOfTheBlessedGrafRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your end step, create x 1/1 white spirit creature tokens with flying, where x is the number of opponents who control more lands than you"];
}
