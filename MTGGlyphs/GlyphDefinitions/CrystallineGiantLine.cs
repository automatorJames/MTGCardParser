namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Crystalline Giant, held whole with what it means.</summary>
/// <exampledoc>Crystalline Giant</exampledoc>
[WholeLine]
public class CrystallineGiantLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of combat on your turn, choose a kind of counter at random that this creature doesn't have on it from among flying, first strike, deathtouch, hexproof, lifelink, menace, reach, trample, vigilance, and +1/+1. put a counter of that kind on this creature"];

    // ChoiceOf at random (Manner AtRandom) among the kinds of counter it doesn't have (each option gated on HasCountersCondition, negated).
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("CombatPhase", "Beginning", You)),
        new Ir.ChoiceOf(
            [
                new Ir.Conditional(
                    new Ir.HasCountersCondition(ThisCard, new("flying", 1, Bound: "OrMore"), true, "Has"),
                    new Ir.PutCounters(ThisCard, new("flying", 1))),
                new Ir.Conditional(
                    new Ir.HasCountersCondition(ThisCard, new("first strike", 1, Bound: "OrMore"), true, "Has"),
                    new Ir.PutCounters(ThisCard, new("first strike", 1))),
                new Ir.Conditional(
                    new Ir.HasCountersCondition(ThisCard, new("deathtouch", 1, Bound: "OrMore"), true, "Has"),
                    new Ir.PutCounters(ThisCard, new("deathtouch", 1))),
                new Ir.Conditional(
                    new Ir.HasCountersCondition(ThisCard, new("hexproof", 1, Bound: "OrMore"), true, "Has"),
                    new Ir.PutCounters(ThisCard, new("hexproof", 1))),
                new Ir.Conditional(
                    new Ir.HasCountersCondition(ThisCard, new("lifelink", 1, Bound: "OrMore"), true, "Has"),
                    new Ir.PutCounters(ThisCard, new("lifelink", 1))),
                new Ir.Conditional(
                    new Ir.HasCountersCondition(ThisCard, new("menace", 1, Bound: "OrMore"), true, "Has"),
                    new Ir.PutCounters(ThisCard, new("menace", 1))),
                new Ir.Conditional(
                    new Ir.HasCountersCondition(ThisCard, new("reach", 1, Bound: "OrMore"), true, "Has"),
                    new Ir.PutCounters(ThisCard, new("reach", 1))),
                new Ir.Conditional(
                    new Ir.HasCountersCondition(ThisCard, new("trample", 1, Bound: "OrMore"), true, "Has"),
                    new Ir.PutCounters(ThisCard, new("trample", 1))),
                new Ir.Conditional(
                    new Ir.HasCountersCondition(ThisCard, new("vigilance", 1, Bound: "OrMore"), true, "Has"),
                    new Ir.PutCounters(ThisCard, new("vigilance", 1))),
                new Ir.Conditional(
                    new Ir.HasCountersCondition(ThisCard, new("+1/+1", 1, Bound: "OrMore"), true, "Has"),
                    new Ir.PutCounters(ThisCard, new("+1/+1", 1)))],
            "AtRandom"));
}
