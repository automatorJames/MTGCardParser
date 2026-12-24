namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Taskmaster, Mercenary Mimic, held whole with what it means.</summary>
/// <exampledoc>Taskmaster, Mercenary Mimic</exampledoc>
[WholeLine]
public class TaskmasterMercenaryMimicLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["photographic reflexes — at the beginning of your first main phase, until your next turn, taskmaster becomes a copy of up to one target creature on the battlefield or creature card in a graveyard, except his name is ", Nib.This, " and he's a legendary human mercenary villain creature"];

    // Up to one target creature on the battlefield or creature card in a graveyard (Zone Battlefield/Graveyard), copied until your next turn with KeepsName and Legendary Human Mercenary Villain Creature.
    public Ir.IrNode Means => new Ir.FlavorAbility(
        "photographic reflexes",
        new Ir.TriggeredAbility(
            new Ir.PhaseEvent(new("MainPhase", "Beginning", You)),
            new Ir.BecomeCopy(
                ThisCard,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Creature], Zone: new("Battlefield/Graveyard")),
                    UpTo: true),
                "Becomes",
                new Ir.UntilPhase(new("Turn", Whose: You, Next: true)),
                [
                    new Ir.KeepsName(),
                    new Ir.BecomesAspect(
                        new Ir.Reference(null, "he"),
                        [Supertype.Legendary, CreatureType.Human, CreatureType.Mercenary, CreatureType.Villain, CardType.Creature],
                        false)])));
}
