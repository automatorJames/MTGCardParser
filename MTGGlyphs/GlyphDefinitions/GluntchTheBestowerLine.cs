namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Gluntch, the Bestower, held whole with what it means.</summary>
/// <exampledoc>Gluntch, the Bestower</exampledoc>
[WholeLine]
public class GluntchTheBestowerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your end step, choose a player. they put two +1/+1 counters on a creature they control. choose a second player to draw a card. then choose a third player to create two treasure tokens"];

    // Of two players: one is first, the other second, and there is no third.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", You)),
        new Ir.ChoiceOf(
            [
                Steps(
                    new Ir.PlayerDoes(
                        You,
                        new Ir.PutCounters(
                            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl)),
                            new("+1/+1", 2))),
                    new Ir.Draw(Player(Ir.PlayerKind.EachOpponent), 1)),
                Steps(
                    new Ir.PlayerDoes(
                        Player(Ir.PlayerKind.EachOpponent),
                        new Ir.PutCounters(
                            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl)),
                            new("+1/+1", 2))),
                    new Ir.Draw(You, 1))],
            Chooser: You));
}
