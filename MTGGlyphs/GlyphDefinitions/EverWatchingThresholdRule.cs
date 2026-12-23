namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Ever-Watching Threshold, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Ever-Watching Threshold</exampledoc>
/// <examplecapture>whenever an opponent attacks, if they attacked you and/or a planeswalker you control, draw a card</examplecapture>
[Fallback]
public class EverWatchingThresholdRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an opponent attacks, if they attacked you and/or a planeswalker you control, draw a card"];

    // One opponent in a two-player game. They can attack only you and your permanents.
    public Ir.IrNode Means => new Ir.TriggeredAbility(new Ir.PlayerEvent(Player(Ir.PlayerKind.AnyOpponent), "Attacks"), new Ir.Draw(You, 1));
}
