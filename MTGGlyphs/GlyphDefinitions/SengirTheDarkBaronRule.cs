namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Sengir, the Dark Baron, held whole with what it means.</summary>
/// <exampledoc>Sengir, the Dark Baron</exampledoc>
[Fallback]
public class SengirTheDarkBaronRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever another player loses the game, you gain life equal to that player's life total as the turn began"];

    // As Blood Tyrant; with two players the game ends there.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.EffectEvent(new Ir.GameOutcome(Player(Ir.PlayerKind.AnyOpponent), "Lose")),
        new Ir.GainLife(You, new Ir.LifeTotal(Player(Ir.PlayerKind.AnyOpponent))));
}
