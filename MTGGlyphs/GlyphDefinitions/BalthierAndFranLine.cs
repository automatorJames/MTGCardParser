namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Balthier and Fran, held whole with what it means.</summary>
/// <exampledoc>Balthier and Fran</exampledoc>
[WholeLine]
public class BalthierAndFranLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a vehicle crewed by ", Nib.This, " this turn attacks, if it's the first combat phase of the turn, you may pay {1}{r}{g}. if you do, after this phase, there is an additional combat phase"];

    // A vehicle it crewed attacks in the first combat: pay {1}{R}{G} for another combat.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([new("Vehicle", "ArtifactType")], With: [new Ir.Related(Ir.Relation.CrewedBy, ThisCard)])),
            ["Attacks"]),
        Steps(
            new Ir.Optional(new Ir.PayCost(new Ir.PayMana(["{1}", "{r}", "{g}"]), You), You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                new Ir.AdditionalPhase("CombatPhase", "AfterThisPhase", "One"))),
        new Ir.ItsPhase(new("CombatPhase"), First: true));
}
