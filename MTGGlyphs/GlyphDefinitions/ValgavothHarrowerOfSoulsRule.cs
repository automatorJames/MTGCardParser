namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Valgavoth, Harrower of Souls, held whole with what it means.</summary>
/// <exampledoc>Valgavoth, Harrower of Souls</exampledoc>
[Fallback]
public class ValgavothHarrowerOfSoulsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an opponent loses life for the first time during each of their turns, put a +1/+1 counter on valgavoth and draw a card"];

    // On the opponent's own turn.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(Player(Ir.PlayerKind.AnyOpponent), "LosesLife", "FirstTimeEachTurn"),
        Steps(new Ir.PutCounters(ThisCard, new("+1/+1", 1)), new Ir.Draw(You, 1)),
        new Ir.ItsPhase(new("Turn", Whose: Player(Ir.PlayerKind.AnyOpponent))));
}
