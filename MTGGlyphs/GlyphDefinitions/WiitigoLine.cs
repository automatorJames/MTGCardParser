namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Wiitigo, held whole with what it means.</summary>
/// <exampledoc>Wiitigo</exampledoc>
[WholeLine]
public class WiitigoLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, put a +1/+1 counter on this creature if it has blocked or been blocked since your last upkeep. otherwise, remove a +1/+1 counter from it"];

    // A +1/+1 counter if it blocked or was blocked since your last upkeep (Span SinceYourLastUpkeep: the one before this upkeep), otherwise one removed.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        new Ir.Conditional(
            new Ir.Happened(new Ir.ObjectEvent(ThisCard, ["Blocked", "WasBlocked"]), "SinceYourLastUpkeep"),
            new Ir.PutCounters(ThisCard, new("+1/+1", 1)),
            new Ir.RemoveCounters(ThisCard, new("+1/+1", 1))));
}
