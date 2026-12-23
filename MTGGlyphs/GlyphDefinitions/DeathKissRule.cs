namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Death Kiss, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Death Kiss</exampledoc>
/// <examplecapture>whenever a creature an opponent controls attacks one of your opponents, double its power until end of turn</examplecapture>
[TokenizationOrder(-9)]
public class DeathKissRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature an opponent controls attacks one of your opponents, double its power until end of turn"];
}
