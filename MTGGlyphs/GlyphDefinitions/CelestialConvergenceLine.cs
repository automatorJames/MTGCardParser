namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Celestial Convergence, held whole with what it means.</summary>
/// <exampledoc>Celestial Convergence</exampledoc>
[WholeLine]
public class CelestialConvergenceLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, remove an omen counter from this enchantment. if there are no omen counters on this enchantment, the player with the highest life total wins the game. if two or more players are tied for highest life total, the game is a draw"];

    // Two-player reading: when the last omen counter goes, a draw if both life totals are equal, else the player with more life wins.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        Steps(
            new Ir.RemoveCounters(ThisCard, new("omen", 1)),
            new Ir.Conditional(
                new Ir.HasCountersCondition(ThisCard, new("omen", 0)),
                new Ir.Conditional(
                    new Ir.CompareCount(
                        new Ir.LifeTotal(You),
                        Ir.Comparison.Equal,
                        new Ir.LifeTotal(Player(Ir.PlayerKind.EachOpponent))),
                    new Ir.GameOutcome(You, "Draw"),
                    new Ir.GameOutcome(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new([Ir.ObjectKind.Player], With: [new Ir.Compared("More", Player(Ir.PlayerKind.EachOtherPlayer))])),
                        "Win")))));
}
