namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Bewitching Leechcraft, held whole with what it means.</summary>
/// <exampledoc>Bewitching Leechcraft</exampledoc>
[WholeLine]
public class BewitchingLeechcraftLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["enchanted creature has \"if this creature would untap during your untap step, remove a +1/+1 counter from it instead. if you do, untap it.\" (otherwise, it doesn't untap"];

    public override Joiner Joiner => Joiner.None;

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.GrantAbility(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])),
            new Ir.ReplacementAbility(
                new Ir.Replacement(
                    new Ir.WouldHappen(ThisCard, new Ir.Untap(ThisCard, new Ir.DuringPhase(new("UntapStep", Whose: You)))),
                    new Ir.Conditional(
                        new Ir.HasCountersCondition(ThisCard, new("+1/+1", null)),
                        Steps(new Ir.RemoveCounters(ThisCard, new("+1/+1", 1)), new Ir.Untap(ThisCard)))))));
}
