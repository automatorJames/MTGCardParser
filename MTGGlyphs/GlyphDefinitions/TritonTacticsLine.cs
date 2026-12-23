namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Triton Tactics, held whole with what it means.</summary>
/// <exampledoc>Triton Tactics</exampledoc>
[WholeLine]
public class TritonTacticsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["up to two target creatures each get +0/+3 until end of turn. untap those creatures. at this turn's next end of combat, tap each creature that was blocked by one of those creatures this turn and it doesn't untap during its controller's next untap step"];

    // Untap the targets (bound to them); at end of combat (as Glyph of Doom), tap each creature blocked by one of the targets this turn (WasBlockedBy with Other = the targets); each doesn't untap during its controller's next untap step.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.SpellAbility(
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), 2, true, Binding: "#1"),
                    0,
                    3,
                    Duration: new Ir.UntilPhase(new("EndOfTurn")))),
            new Ir.SpellAbility(new Ir.Untap(new Ir.Reference("#1", "those creatures", "creatures"))),
            new Ir.TriggeredAbility(
                new Ir.PhaseEvent(new("EndOfCombatStep", "End")),
                Steps(
                    new Ir.Tap(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [CardType.Creature],
                                With: [
                                    new Ir.Satisfying(
                                        new Ir.Happened(
                                            new Ir.ObjectEvent(
                                                null,
                                                ["WasBlockedBy"],
                                                Other: new Ir.Reference("#1", "those creatures", "creatures")),
                                            "ThisTurn"))]),
                            Binding: "#2")),
                    new Ir.DoesntUntap(
                        new Ir.Reference("#2", "it"),
                        new(
                            "UntapStep",
                            Whose: new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference(null, "its")),
                            Next: true))))]);
}
