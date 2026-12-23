namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Ral and the Implicit Maze, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Ral and the Implicit Maze</exampledoc>
/// <examplecapture>iii — create a spellgorger weird token</examplecapture>
[TokenizationOrder(-9)]
public class RalAndTheImplicitMazeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["iii — create a spellgorger weird token"];
}
