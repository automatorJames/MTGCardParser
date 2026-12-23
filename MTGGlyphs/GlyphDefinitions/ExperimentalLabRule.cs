namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Experimental Lab // Staff Room, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Experimental Lab // Staff Room</exampledoc>
/// <examplecapture>whenever a creature you control deals combat damage to a player, turn that creature face up or put a +1/+1 counter on it</examplecapture>
[TokenizationOrder(-9)]
public class ExperimentalLabRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature you control deals combat damage to a player, turn that creature face up or put a +1/+1 counter on it"];
}
