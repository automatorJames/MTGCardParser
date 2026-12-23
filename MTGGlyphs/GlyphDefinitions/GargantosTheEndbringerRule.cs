namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Gargantos, the Endbringer, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Gargantos, the Endbringer</exampledoc>
/// <examplecapture>whenever gargantos deals combat damage to an opponent, he deals that much damage to each other opponent</examplecapture>
[TokenizationOrder(-9)]
public class GargantosTheEndbringerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever gargantos deals combat damage to an opponent, he deals that much damage to each other opponent"];

    // No other opponent in a two-player game.
    public Ir.IrNode Means => Nothing;
}
