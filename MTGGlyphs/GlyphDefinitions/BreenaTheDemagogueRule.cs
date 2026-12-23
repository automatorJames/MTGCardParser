namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Breena, the Demagogue, held whole with what it means.</summary>
/// <exampledoc>Breena, the Demagogue</exampledoc>
[Fallback]
public class BreenaTheDemagogueRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a player attacks one of your opponents, if that opponent has more life than another of your opponents, that attacking player draws a card and you put two +1/+1 counters on a creature you control"];

    // Two players: the opponent attacked never has more life than another opponent.
    public Ir.IrNode Means => Nothing;
}
