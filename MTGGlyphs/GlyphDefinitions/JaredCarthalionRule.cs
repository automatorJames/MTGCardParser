namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Jared Carthalion, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Jared Carthalion</exampledoc>
/// <examplecapture>[+1]: create a 3/3 kavu creature token with trample that's all colors</examplecapture>
[TokenizationOrder(-1)]
public class JaredCarthalionRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[+1]: create a 3/3 kavu creature token with trample that's all colors"];
}
