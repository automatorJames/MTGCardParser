namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Hot Pursuit, held whole with what it means.</summary>
/// <exampledoc>Hot Pursuit</exampledoc>
[WholeLine]
public class HotPursuitLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of combat on your turn, if two or more players have lost the game, gain control of all goaded and/or suspected creatures until end of turn. untap them. they gain haste until end of turn"];

    // With two players the game is over once one has lost.
    public Ir.IrNode Means => Nothing;
}
