namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Soul Echo, held whole with what it means.</summary>
/// <exampledoc>Soul Echo</exampledoc>
[WholeLine]
public class SoulEchoLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, sacrifice this enchantment if there are no echo counters on it. otherwise, target opponent may choose that for each 1 damage that would be dealt to you until your next upkeep, you remove an echo counter from this enchantment instead"];

    // With echo counters, the target opponent may have damage to you remove echo counters instead until your next upkeep.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        new Ir.Conditional(
            new Ir.HasCountersCondition(ThisCard, new("echo", 0)),
            new Ir.Sacrifice(You, ThisCard),
            new Ir.Optional(
                new Ir.Lasting(
                    new Ir.GrantAbility(
                        ThisCard,
                        new Ir.ReplacementAbility(
                            new Ir.Replacement(
                                new Ir.WouldHappen(null, new Ir.DealDamage(null, [new(null, You)])),
                                new Ir.Instead(new Ir.RemoveCounters(ThisCard, new("echo", new Ir.Special("ThatMany"))))))),
                    new Ir.UntilPhase(new("Upkeep", Whose: You, Next: true))),
                Player(Ir.PlayerKind.TargetOpponent))));
}
