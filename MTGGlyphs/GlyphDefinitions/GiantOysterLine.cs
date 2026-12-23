namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Giant Oyster, held whole with what it means.</summary>
/// <exampledoc>Giant Oyster</exampledoc>
[WholeLine]
public class GiantOysterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: for as long as this creature remains tapped, target tapped creature doesn't untap during its controller's untap step, and at the beginning of each of your draw steps, put a -1/-1 counter on that creature. when this creature leaves the battlefield or becomes untapped, remove all -1/-1 counters from the creature"];

    // Locked and shrinking each of your draw steps while the Oyster stays tapped; the counters off as it untaps or leaves.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf()],
        Steps(
            new Ir.DoesntUntap(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], [TapState.Tapped]), Binding: "#2"),
                new("UntapStep", Whose: new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference(null, "its"))),
                new Ir.Did(new Ir.Remains(ThisCard, "Tapped"))),
            new Ir.Lasting(
                new Ir.Delayed(
                    new Ir.PhaseEvent(new("DrawStep", "Beginning", You)),
                    new Ir.PutCounters(new Ir.Reference("#2", "that creature", "creature"), new("-1/-1", 1))),
                new Ir.UntilEvent(new Ir.ObjectEvent(ThisCard, ["LeavesTheBattlefield", "BecomesUntapped"]))),
            new Ir.Delayed(
                new Ir.ObjectEvent(ThisCard, ["LeavesTheBattlefield", "BecomesUntapped"]),
                new Ir.RemoveCounters(new Ir.Reference("#2", "the creature", "creature"), new("-1/-1", new Ir.Special("All"))))));
}
