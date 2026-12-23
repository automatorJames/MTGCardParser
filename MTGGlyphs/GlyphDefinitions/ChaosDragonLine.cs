namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Chaos Dragon, held whole with what it means.</summary>
/// <exampledoc>Chaos Dragon</exampledoc>
[WholeLine]
public class ChaosDragonLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of combat on your turn, each player rolls a d20. if one or more opponents had the highest result, this creature can't attack those players or planeswalkers they control this combat"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("CombatPhase", "Beginning", You)),
        Steps(
            new Ir.RollDice(You, 1, 20),
            new Ir.LetVariable(
                Steps(
                    new Ir.RollDice(Player(Ir.PlayerKind.AnyOpponent), 1, 20),
                    new Ir.Conditional(
                        new Ir.CompareCount(new Ir.Special("LastDieRoll"), Ir.Comparison.GreaterOrEqual, new Ir.Variable("X")),
                        new Ir.CombatRestriction(ThisCard, ["Attack"], Duration: new Ir.ThisTurn("Combat")))),
                "X",
                new Ir.Special("LastDieRoll"))));
}
