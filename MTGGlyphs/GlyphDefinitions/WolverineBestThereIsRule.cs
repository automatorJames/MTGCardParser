namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Wolverine, Best There Is, held whole with what it means.</summary>
/// <exampledoc>Wolverine, Best There Is</exampledoc>
[Fallback]
public class WolverineBestThereIsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each end step, if wolverine dealt damage to another creature this turn, put a +1/+1 counter on him"];

    // Any player's end step; the creature may have died.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning")),
        new Ir.PutCounters(ThisCard, new("+1/+1", 1)),
        new Ir.Happened(new Ir.ObjectEvent(ThisCard, ["DealtDamageToAnotherCreature"]), "ThisTurn"));
}
