namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Cogwork Librarian, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Cogwork Librarian</exampledoc>
/// <examplecapture>if you do, put this card into that booster pack</examplecapture>
[TokenizationOrder(-1)]
public class CogworkLibrarianRule2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you do, put this card into that booster pack"];
}
