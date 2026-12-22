namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Grenzo's Ruffians, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Grenzo's Ruffians</exampledoc>
/// <examplecapture>whenever this creature deals combat damage to an opponent, it deals that much damage to each other opponent</examplecapture>
[TokenizationOrder(-1)]
public class GrenzosRuffiansRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature deals combat damage to an opponent, it deals that much damage to each other opponent"];

    // No other opponent in a two-player game.
    public Ir.IrNode Means => Nothing;
}
