namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Arzakon, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Arzakon</exampledoc>
/// <examplecapture>(it's a {0} artifact with "{t}, sacrifice this token: add three mana of any one color</examplecapture>
[TokenizationOrder(-1)]
public class ArzakonRule2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["(it's a {0} artifact with \"{t}, sacrifice this token: add three mana of any one color"];
}
