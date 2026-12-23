namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Infinite Authority, held whole with what it means.</summary>
/// <exampledoc>Infinite Authority</exampledoc>
[WholeLine]
public class InfiniteAuthorityLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever enchanted creature blocks or becomes blocked by a creature with toughness 3 or less, destroy the other creature at end of combat. at the beginning of the next end step, if that creature was destroyed this way, put a +1/+1 counter on the first creature"];

    // Small foes it fights destroyed at end of combat; a counter for each at the end step.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.CombatEncounterEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted]), Binding: "#1"),
            "BlocksOrBecomesBlockedBy",
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CardType.Creature], With: [new Ir.CharacteristicBound(["Toughness"], 3, Ir.Comparison.LessOrEqual)]),
                Binding: "#2")),
        new Ir.Delayed(
            new Ir.PhaseEvent(new("EndOfCombatStep", "End")),
            Steps(
                new Ir.Destroy(new Ir.Reference("#2", "the other creature", "creature")),
                new Ir.Conditional(
                    new Ir.IsInZone(new Ir.Reference("#2", "the other creature", "creature"), new("Graveyard")),
                    new Ir.Delayed(
                        new Ir.PhaseEvent(new("EndStep", "Beginning", Next: true)),
                        new Ir.PutCounters(new Ir.Reference("#1", "the first creature", "creature"), new("+1/+1", 1)))))));
}
