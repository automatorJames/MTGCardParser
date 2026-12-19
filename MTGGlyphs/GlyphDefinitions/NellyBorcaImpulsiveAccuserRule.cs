namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Nelly Borca, Impulsive Accuser, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Nelly Borca, Impulsive Accuser</exampledoc>
/// <examplecapture>whenever one or more creatures an opponent controls deal combat damage to one or more of your opponents, you and the controller of those creatures each draw a card</examplecapture>
[TokenizationOrder(-1)]
public class NellyBorcaImpulsiveAccuserRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more creatures an opponent controls deal combat damage to one or more of your opponents, you and the controller of those creatures each draw a card"];
}
