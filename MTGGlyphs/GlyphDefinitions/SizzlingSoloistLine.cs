namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sizzling Soloist, held whole with what it means.</summary>
/// <exampledoc>Sizzling Soloist</exampledoc>
[WholeLine]
public class SizzlingSoloistLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["alliance — whenever another creature you control enters, target creature an opponent controls can't block this turn. if this is the second time this ability has resolved this turn, that creature attacks during its controller's next combat phase if able"];

    // The second time it resolves this turn, a delayed trigger at the beginning of that creature's controller's next combat makes it attack that combat if able.
    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Alliance",
        new Ir.TriggeredAbility(
            new Ir.ObjectEvent(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([CardType.Creature], Controller: YouControl),
                    Other: true,
                    Binding: "#1"),
                ["EntersTheBattlefield"]),
            Steps(
                new Ir.CombatRestriction(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                        Binding: "#2"),
                    ["Block"],
                    Duration: new Ir.ThisTurn()),
                new Ir.Conditional(
                    new Ir.AbilityResolvedNthTime("Second"),
                    new Ir.Delayed(
                        new Ir.PhaseEvent(
                            new(
                                "CombatPhase",
                                "Beginning",
                                new Ir.PlayerSelector(
                                    Ir.PlayerKind.ControllerOf,
                                    new Ir.Reference("#2", "that creature", "creature")),
                                true)),
                        new Ir.MustCombat(new Ir.Reference("#2", "that creature", "creature"), ["Attack"], "ThisCombat"))))));
}
