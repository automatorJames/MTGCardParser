namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Greensleeves, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Greensleeves</exampledoc>
/// <examplecapture>[+2]: create a giant badger token</examplecapture>
[TokenizationOrder(-9)]
public class GreensleevesRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[+2]: create a giant badger token"];
}
