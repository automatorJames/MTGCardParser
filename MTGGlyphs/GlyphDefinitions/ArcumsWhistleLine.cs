namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Arcum's Whistle, held whole with what it means.</summary>
/// <exampledoc>Arcum's Whistle</exampledoc>
[WholeLine]
public class ArcumsWhistleLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{3}, {t}: choose target non-wall creature the active player has controlled continuously since the beginning of the turn. that player may pay {x}, where x is that creature's mana value. if they don't pay, the creature attacks this turn if able, and at the beginning of the next end step, destroy it if it didn't attack this turn. activate only before attackers are declared"];

    // Target non-wall creature the active player has controlled continuously since the turn began; the active player may pay {x}, its mana value. If they don't, it attacks this turn if able and is destroyed at the next end step if it didn't attack. Only before attackers are declared.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.PayMana(["{3}"]), new Ir.TapSelf()],
                Steps(
                    new Ir.LetVariable(
                        new Ir.Optional(
                            new Ir.PayCost(new Ir.PayMana(["{x}"]), Player(Ir.PlayerKind.ActivePlayer)),
                            Player(Ir.PlayerKind.ActivePlayer)),
                        "X",
                        new Ir.CharacteristicOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Target,
                                new(
                                    [CardType.Creature],
                                    [Not(CreatureType.Wall), new("ControlledSinceBeginningOfTurn", Vocabulary: "History")],
                                    new(Player(Ir.PlayerKind.ActivePlayer))),
                                Binding: "#1"),
                            "ManaValue")),
                    new Ir.Conditional(
                        new Ir.OutcomeCondition(Player(Ir.PlayerKind.ActivePlayer), "DidNot"),
                        Steps(
                            new Ir.MustCombat(new Ir.Reference("#1", "that creature", "creature"), ["Attack"], "ThisTurn"),
                            new Ir.Delayed(
                                new Ir.PhaseEvent(new("EndStep", "Beginning", Next: true)),
                                new Ir.Conditional(
                                    new Ir.Happened(new Ir.ObjectEvent(new Ir.Reference(null, "it"), ["DidntAttack"]), "ThisTurn"),
                                    new Ir.Destroy(new Ir.Reference(null, "it")))))))),
            new Ir.ActivationLimits([new("Before", new("DeclareAttackers"))])]);
}
