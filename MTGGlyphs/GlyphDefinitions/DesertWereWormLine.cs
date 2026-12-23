namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Desert Were-Worm, held whole with what it means.</summary>
/// <exampledoc>Desert Were-Worm</exampledoc>
[WholeLine]
public class DesertWereWormLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you attack with creatures with total power 12 or greater for the first time each turn, untap all attacking creatures. after this phase, there is an additional combat phase"];

    // Attacking with 12 or more power untaps the attackers for another combat, once each turn.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.TriggeredAbility(
                new Ir.PlayerAction(
                    You,
                    "AttackedWith",
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), new Ir.Special("OneOrMore"))),
                Steps(
                    new Ir.Untap(
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], [CombatState.Attacking], YouControl))),
                    new Ir.AdditionalPhase("CombatPhase", "AfterThisPhase", "One")),
                new Ir.CompareCount(
                    new Ir.TotalOf(
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], [CombatState.Attacking], YouControl)),
                        "Power"),
                    Ir.Comparison.GreaterOrEqual,
                    12)),
            new Ir.ActivationLimits([new("OnceEachTurn")])]);
}
