namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Bounty of the Hunt, held whole with what it means.</summary>
/// <exampledoc>Bounty of the Hunt</exampledoc>
[WholeLine]
public class BountyOfTheHuntLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["distribute three +1/+1 counters among one, two, or three target creatures. for each +1/+1 counter you put on a creature this way, remove a +1/+1 counter from that creature at the beginning of the next cleanup step"];

    // Distributes three +1/+1 counters and schedules a per-creature cleanup delayed trigger removing each creature's own count (EffectContext.DistributedCounts).
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.DistributeCounters(
                new("+1/+1", 3),
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature]), Binding: "#1"),
                "OneTwoOrThree",
                true),
            new Ir.Delayed(
                new Ir.PhaseEvent(new("CleanupStep", "Beginning", Next: true)),
                new Ir.RemoveCounters(new Ir.ObjectSelector(Ir.Quantifier.Those, new()), new("+1/+1", new Ir.Special("ThatMany"))))));
}
