namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Cunning Rhetoric, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Cunning Rhetoric</exampledoc>
/// <examplecapture>whenever an opponent attacks you and/or one or more planeswalkers you control, exile the top card of that player's library</examplecapture>
[TokenizationOrder(-1)]
public class CunningRhetoricRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an opponent attacks you and/or one or more planeswalkers you control, exile the top card of that player's library"];
}
