namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Sacred Knight, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Sacred Knight</exampledoc>
/// <examplecapture>this creature can't be blocked by black and/or red creatures</examplecapture>
[TokenizationOrder(-9)]
public class SacredKnightRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this creature can't be blocked by black and/or red creatures"];
}
