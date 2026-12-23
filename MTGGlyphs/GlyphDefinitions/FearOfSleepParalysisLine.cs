namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Fear of Sleep Paralysis, held whole with what it means.</summary>
/// <exampledoc>Fear of Sleep Paralysis</exampledoc>
[WholeLine]
public class FearOfSleepParalysisLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["stun counters can't be removed from permanents your opponents control. (they won't untap if they have stun counters"];

    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.PlayerCant(Player(Ir.PlayerKind.EachOpponent), "LoseStunCounters"));
}
