namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Vexing Radgull, held whole with what it means.</summary>
/// <exampledoc>Vexing Radgull</exampledoc>
[WholeLine]
public class VexingRadgullLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature deals combat damage to a player, that player gets two rad counters if they don't have any rad counters. otherwise, proliferate. (choose any number of permanents and/or players, then give each another counter of each kind already there"];

    // Rad counters for the player dealt damage when they have none, else proliferate.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]),
        new Ir.Conditional(
            new Ir.HasCountersCondition(new Ir.Reference(null, "that player"), new("rad", null), true, "Has"),
            new Ir.PutCounters(new Ir.Reference(null, "that player"), new("rad", 2)),
            new Ir.KeywordAction([new("Proliferate")])));
}
