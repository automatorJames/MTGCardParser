namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Galadriel, Elven-Queen, held whole with what it means.</summary>
/// <exampledoc>Galadriel, Elven-Queen</exampledoc>
[WholeLine]
public class GaladrielElvenQueenLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["will of the council — at the beginning of combat on your turn, if another elf entered the battlefield under your control this turn, starting with you, each player votes for dominion or guidance. if dominion gets more votes, the ring tempts you, then you put a +1/+1 counter on your ring-bearer. if guidance gets more votes or the vote is tied, draw a card"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("CombatPhase", "Beginning", You)),
        Steps(
            new Ir.Vote(["dominion", "guidance"]),
            new Ir.Conditional(
                new Ir.VoteWon("dominion"),
                Steps(
                    new Ir.KeywordAction([new("TheRingTemptsYou")]),
                    new Ir.PutCounters(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new([CardType.Creature], [new("RingBearer", Vocabulary: "PermanentDesignation")], YouControl)),
                        new("+1/+1", 1)))),
            new Ir.Conditional(new Ir.VoteWon("guidance", true), new Ir.Draw(You, 1))),
        new Ir.Happened(
            new Ir.ObjectEvent(new Ir.ObjectSelector(Ir.Quantifier.Any, new([CreatureType.Elf]), Other: true), ["Entered"], You),
            "ThisTurn"));
}
