namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Oracle en-Vec, held whole with what it means.</summary>
/// <exampledoc>Oracle en-Vec</exampledoc>
[WholeLine]
public class OracleEnVecLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: target opponent chooses any number of creatures they control. during that player's next turn, the chosen creatures attack if able, and other creatures can't attack. at the beginning of that turn's end step, destroy each of the chosen creatures that didn't attack this turn. activate only during your turn"];

    // Chosen creatures carried into that player's next upkeep delayed trigger (even 0 or 1); chosen attack if able, unchosen can't attack, and chosen that didn't attack are destroyed at end step.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.TapSelf()],
                Steps(
                    new Ir.ChooseEffect(
                        new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"),
                        From: [
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new([CardType.Creature], Controller: new(new Ir.Reference("#1", "they", "opponent"))),
                                new Ir.Special("AnyNumber"),
                                Binding: "#2")]),
                    new Ir.Delayed(
                        new Ir.PhaseEvent(new("Upkeep", "Beginning", new Ir.Reference("#1", "that player"), true)),
                        Steps(
                            new Ir.Lasting(
                                new Ir.MustCombat(
                                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([CardType.Creature], [Ir.Provenance.Chosen])),
                                    ["Attack"]),
                                new Ir.ThisTurn()),
                            new Ir.CombatRestriction(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new(
                                        [CardType.Creature],
                                        [Not(Ir.Provenance.Chosen)],
                                        new(new Ir.Reference("#1", "that player")))),
                                ["Attack"],
                                Duration: new Ir.ThisTurn()),
                            new Ir.Delayed(
                                new Ir.PhaseEvent(new("EndStep", "Beginning", Next: true)),
                                new Ir.Destroy(
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.Those,
                                        new(
                                            [CardType.Creature],
                                            [Ir.Provenance.Chosen],
                                            With: [
                                                new Ir.Satisfying(
                                                    new Ir.Happened(new Ir.ObjectEvent(null, ["DidntAttack"]), "ThisTurn"))])))))))),
            new Ir.ActivationLimits([new("During", new("Turn", Whose: You))])]);
}
