namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Shambling Swarm, held whole with what it means.</summary>
/// <exampledoc>Shambling Swarm</exampledoc>
[WholeLine]
public class ShamblingSwarmLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature dies, distribute three -1/-1 counters among one, two, or three target creatures. for each -1/-1 counter you put on a creature this way, remove a -1/-1 counter from that creature at the beginning of the next end step"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Dies"]),
        Steps(
            new Ir.DistributeCounters(
                new("-1/-1", 3),
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature]), Binding: "#1"),
                "OneTwoOrThree",
                true),
            new Ir.Delayed(
                new Ir.PhaseEvent(new("EndStep", "Beginning", Next: true)),
                new Ir.RemoveCounters(new Ir.Reference("#1", "those creatures"), new("-1/-1", new Ir.Special("ThatMany"))))));
}
