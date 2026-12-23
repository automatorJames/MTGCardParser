namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Agitator Ant, held whole with what it means.</summary>
/// <exampledoc>Agitator Ant</exampledoc>
[WholeLine]
public class AgitatorAntLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your end step, each player may put two +1/+1 counters on a creature they control. goad each creature that had counters put on it this way. (until your next turn, those creatures attack each combat if able and attack a player other than you if able"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", You)),
        Steps(
            Steps(
                new Ir.Optional(
                    new Ir.PutCounters(
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl), Binding: "#1"),
                        new("+1/+1", 2)),
                    You),
                new Ir.Conditional(
                    new Ir.OutcomeCondition(You, "Did"),
                    new Ir.KeywordAction([new("Goad")], Objects: new Ir.Reference("#1", "it")))),
            Steps(
                new Ir.Optional(
                    new Ir.PutCounters(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.EachOpponent))),
                            Binding: "#2"),
                        new("+1/+1", 2)),
                    Player(Ir.PlayerKind.EachOpponent)),
                new Ir.Conditional(
                    new Ir.OutcomeCondition(Player(Ir.PlayerKind.EachOpponent), "Did"),
                    new Ir.KeywordAction([new("Goad")], Objects: new Ir.Reference("#2", "it"))))));
}
