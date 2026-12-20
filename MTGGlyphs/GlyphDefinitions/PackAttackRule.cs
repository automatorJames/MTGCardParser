namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Pack Attack, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Pack Attack</exampledoc>
/// <examplecapture>attacking creatures get +x/+0 until end of turn, where x is the number of players being attacked</examplecapture>
[TokenizationOrder(-1)]
public class PackAttackRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["attacking creatures get +x/+0 until end of turn, where x is the number of players being attacked"];
}
