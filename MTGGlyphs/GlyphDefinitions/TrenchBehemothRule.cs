namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Trench Behemoth, held whole with what it means.</summary>
/// <exampledoc>Trench Behemoth</exampledoc>
[Fallback]
public class TrenchBehemothRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["landfall — whenever a land you control enters, target creature an opponent controls attacks during its controller's next combat phase if able"];

    // As Sizzling Soloist.
    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Landfall",
        new Ir.TriggeredAbility(
            new Ir.ObjectEvent(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Land], Controller: YouControl)),
                ["EntersTheBattlefield"]),
            Steps(
                new Ir.ChooseEffect(
                    You,
                    From: [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                            Binding: "#2")]),
                new Ir.Delayed(
                    new Ir.PhaseEvent(
                        new(
                            "CombatPhase",
                            "Beginning",
                            new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#2", "its")),
                            true)),
                    new Ir.MustCombat(new Ir.Reference("#2", "that creature"), ["Attack"], "ThisCombat")))));
}
