namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Cogwork Librarian, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Cogwork Librarian</exampledoc>
/// <examplecapture>as you draft a card, you may draft an additional card from that booster pack</examplecapture>
[TokenizationOrder(-1)]
public class CogworkLibrarianRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as you draft a card, you may draft an additional card from that booster pack"];
}
