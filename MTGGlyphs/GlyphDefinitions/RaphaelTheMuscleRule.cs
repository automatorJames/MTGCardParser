namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Raphael, the Muscle, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Raphael, the Muscle</exampledoc>
/// <examplecapture>double all damage that creatures you control with counters on them would deal</examplecapture>
[TokenizationOrder(-9)]
public class RaphaelTheMuscleRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["double all damage that creatures you control with counters on them would deal"];
}
