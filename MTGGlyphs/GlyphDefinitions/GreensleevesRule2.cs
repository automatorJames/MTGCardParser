namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Greensleeves, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Greensleeves</exampledoc>
/// <examplecapture>(it's a {1}{g}{g} 2/2 badger creature with "whenever this token blocks, it gets +2/+2 until end of turn</examplecapture>
[TokenizationOrder(-9)]
public class GreensleevesRule2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["(it's a {1}{g}{g} 2/2 badger creature with \"whenever this token blocks, it gets +2/+2 until end of turn"];
}
