namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Runesword, held whole with what it means.</summary>
/// <exampledoc>Runesword</exampledoc>
[WholeLine]
public class RuneswordLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{3}, {t}: target attacking creature gets +2/+0 until end of turn. when that creature leaves the battlefield this turn, sacrifice this artifact. if the creature deals damage to a creature this turn, the creature dealt damage can't be regenerated this turn. if a creature dealt damage by the targeted creature would die this turn, exile that creature instead"];

    // +2/+0 to an attacker; what it damages this turn can't regenerate and is exiled instead of dying; sacrifice when it leaves this turn.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.PayMana(["{3}"]), new Ir.TapSelf()],
                Steps(
                    new Ir.Pump(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([CardType.Creature], [CombatState.Attacking]),
                            Binding: "#1"),
                        2,
                        0,
                        Duration: new Ir.UntilPhase(new("EndOfTurn"))),
                    new Ir.Lasting(
                        new Ir.GrantAbility(
                            new Ir.Reference("#1", "that creature", "creature"),
                            new Ir.StaticAbility(
                                new Ir.CantBeRegenerated(
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new(
                                            [CardType.Creature],
                                            [Ir.DamageHistory.DealtDamageThisTurn],
                                            With: [new Ir.Related(Ir.Relation.DealtDamageBy, ThisCard)])),
                                    new Ir.ThisTurn()))),
                        new Ir.UntilPhase(new("EndOfTurn"))),
                    new Ir.Lasting(
                        new Ir.GrantAbility(
                            new Ir.Reference("#1", "that creature", "creature"),
                            new Ir.ReplacementAbility(
                                new Ir.Replacement(
                                    new Ir.ObjectEvent(
                                        new Ir.ObjectSelector(
                                            Ir.Quantifier.Any,
                                            new(
                                                [CardType.Creature],
                                                [Ir.DamageHistory.DealtDamageThisTurn],
                                                With: [new Ir.Related(Ir.Relation.DealtDamageBy, ThisCard)]),
                                            Binding: "#2"),
                                        ["Die"]),
                                    new Ir.Exile(
                                        new Ir.ObjectSelector(
                                            Ir.Quantifier.Any,
                                            new(
                                                [CardType.Creature],
                                                [Ir.DamageHistory.DealtDamageThisTurn],
                                                With: [new Ir.Related(Ir.Relation.DealtDamageBy, ThisCard)]),
                                            Binding: "#2"))))),
                        new Ir.UntilPhase(new("EndOfTurn"))))),
            new Ir.TriggeredAbility(
                new Ir.ObjectEvent(
                    new Ir.Reference("#1", "that creature", "creature"),
                    ["LeavesTheBattlefield"],
                    Only: "ThisTurn"),
                new Ir.Sacrifice(You, ThisCard))]);
}
