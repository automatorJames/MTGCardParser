namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Ramses, Assassin Lord, held whole with what it means.</summary>
/// <exampledoc>Ramses, Assassin Lord</exampledoc>
[Fallback]
public class RamsesAssassinLordRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a player loses the game, if they were attacked this turn by an assassin you controlled, you win the game"];

    // A two-player game is over once a player has lost.
    public Ir.IrNode Means => Nothing;
}
