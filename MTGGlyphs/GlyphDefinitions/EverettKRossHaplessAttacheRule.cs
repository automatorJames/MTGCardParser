namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Everett K. Ross, Hapless Attaché, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Everett K. Ross, Hapless Attaché</exampledoc>
/// <examplecapture>whenever an opponent attacks you with two or more creatures, draw a card</examplecapture>
[TokenizationOrder(-1)]
public class EverettKRossHaplessAttacheRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an opponent attacks you with two or more creatures, draw a card"];
}
