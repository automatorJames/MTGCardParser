namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Cruel Entertainment, held whole with what it means.</summary>
/// <exampledoc>Cruel Entertainment</exampledoc>
[WholeLine]
public class CruelEntertainmentLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose target player and another target player. the first player controls the second player during the second player's next turn, and the second player controls the first player during the first player's next turn"];

    // Both players, in a two-player game.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ControlPlayer(Player(Ir.PlayerKind.AnyOpponent), "Turn"),
            new Ir.ControlPlayer(You, "Turn", Player(Ir.PlayerKind.AnyOpponent))));
}
