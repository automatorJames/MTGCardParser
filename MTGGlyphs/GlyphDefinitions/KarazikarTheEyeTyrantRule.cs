namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Karazikar, the Eye Tyrant, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Karazikar, the Eye Tyrant</exampledoc>
/// <examplecapture>whenever an opponent attacks another one of your opponents, you and the attacking player each draw a card and lose 1 life</examplecapture>
[Fallback]
public class KarazikarTheEyeTyrantRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an opponent attacks another one of your opponents, you and the attacking player each draw a card and lose 1 life"];

    // No other opponent to attack in a two-player game.
    public Ir.IrNode Means => Nothing;
}
