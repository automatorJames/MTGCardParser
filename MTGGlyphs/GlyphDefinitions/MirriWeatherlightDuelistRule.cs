namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Mirri, Weatherlight Duelist, held whole with what it means.</summary>
/// <exampledoc>Mirri, Weatherlight Duelist</exampledoc>
[Fallback]
public class MirriWeatherlightDuelistRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever mirri attacks, each opponent can't block with more than one creature this combat"];

    // Silent Arbiter's block limit for this combat (one opponent: no more than one blocker)
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        new Ir.Lasting(new Ir.CombatantLimit(1, "Block"), new Ir.UntilPhase(new("EndOfCombatStep"))));
}
