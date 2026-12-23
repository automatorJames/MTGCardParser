namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Ral and the Implicit Maze, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Ral and the Implicit Maze</exampledoc>
/// <examplecapture>(it's a {2}{r} 2/2 weird creature with "whenever you cast a noncreature spell, put a +1/+1 counter on spellgorger weird</examplecapture>
[TokenizationOrder(-9)]
public class RalAndTheImplicitMazeRule2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["(it's a {2}{r} 2/2 weird creature with \"whenever you cast a noncreature spell, put a +1/+1 counter on spellgorger weird"];
}
