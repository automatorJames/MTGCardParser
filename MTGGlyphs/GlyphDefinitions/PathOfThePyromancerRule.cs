namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Path of the Pyromancer, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Path of the Pyromancer</exampledoc>
/// <examplecapture>add {r} for each card discarded this way, then draw that many cards plus one</examplecapture>
[TokenizationOrder(-9)]
public class PathOfThePyromancerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["add {r} for each card discarded this way, then draw that many cards plus one"];
}
