namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Goblin Anarchomancer, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Goblin Anarchomancer</exampledoc>
/// <examplecapture>each spell you cast that's red or green costs {1} less to cast</examplecapture>
[TokenizationOrder(-9)]
public class GoblinAnarchomancerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each spell you cast that's red or green costs {1} less to cast"];
}
