namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Maddening Imp, held whole with what it means.</summary>
/// <exampledoc>Maddening Imp</exampledoc>
[WholeLine]
public class MaddeningImpLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: non-wall creatures the active player controls attack this turn if able. at the beginning of the next end step, destroy each of those creatures that didn't attack this turn. activate only during an opponent's turn and only before combat"];

    // The active player's non-wall creatures attack this turn if able; at the next end step, each of those that didn't attack is destroyed. Only during an opponent's turn, before combat.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.TapSelf()],
                Steps(
                    new Ir.MustCombat(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([CardType.Creature], [Not(CreatureType.Wall)], new(Player(Ir.PlayerKind.ActivePlayer))),
                            Binding: "#1"),
                        ["Attack"],
                        "ThisTurn"),
                    new Ir.Delayed(
                        new Ir.PhaseEvent(new("EndStep", "Beginning", Next: true)),
                        new Ir.Destroy(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Those,
                                new(
                                    [CardType.Creature],
                                    With: [new Ir.Satisfying(new Ir.Happened(new Ir.ObjectEvent(null, ["DidntAttack"]), "ThisTurn"))])))))),
            new Ir.ActivationLimits(
                [new("During", new("Turn", Whose: Player(Ir.PlayerKind.AnyOpponent))), new("Before", new("CombatPhase"))])]);
}
