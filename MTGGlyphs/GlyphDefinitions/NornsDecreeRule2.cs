namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Norn's Decree, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Norn's Decree</exampledoc>
/// <examplecapture>whenever one or more creatures an opponent controls deal combat damage to you, that opponent gets a poison counter</examplecapture>
[TokenizationOrder(-9)]
public class NornsDecreeRule2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more creatures an opponent controls deal combat damage to you, that opponent gets a poison counter"];
}
