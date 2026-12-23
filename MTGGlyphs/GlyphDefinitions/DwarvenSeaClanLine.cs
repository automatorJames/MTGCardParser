namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Dwarven Sea Clan, held whole with what it means.</summary>
/// <exampledoc>Dwarven Sea Clan</exampledoc>
[WholeLine]
public class DwarvenSeaClanLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: choose target attacking or blocking creature whose controller controls an island. this creature deals 2 damage to that creature at end of combat. activate only before the end of combat step"];

    // Target an islander in combat now; 2 damage to it at end of combat.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.TapSelf()],
                Steps(
                    new Ir.ChooseEffect(
                        You,
                        From: [
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Target,
                                new(
                                    [CardType.Creature],
                                    With: [
                                        new Ir.QualifierChoice([CombatState.Attacking, CombatState.Blocking]),
                                        new Ir.Satisfying(
                                            new Ir.Controls(
                                                new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference(null, "who")),
                                                new Ir.ObjectSelector(Ir.Quantifier.Any, new([LandType.Island]))))]),
                                Binding: "#1")]),
                    new Ir.Delayed(
                        new Ir.PhaseEvent(new("EndOfCombatStep", "End")),
                        new Ir.DealDamage(ThisCard, [new(2, new Ir.Reference("#1", "that creature", "creature"))])))),
            new Ir.ActivationLimits([new("Before", new("EndOfCombatStep"))])]);
}
