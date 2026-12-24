namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Concerted Effort, held whole with what it means.</summary>
/// <exampledoc>Concerted Effort</exampledoc>
[WholeLine]
public class ConcertedEffortLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each upkeep, creatures you control gain flying until end of turn if a creature you control has flying. the same is true for fear, first strike, double strike, landwalk, protection, trample, and vigilance"];

    // Each listed keyword a creature you control has, of whatever kind (protection from artifacts, snow swampwalk), all your creatures gain until end of turn.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", Player(Ir.PlayerKind.EachPlayer))),
        new Ir.SharesKeywords(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
            ["Flying", "Fear", "FirstStrike", "DoubleStrike", "Landwalk", "Protection", "Trample", "Vigilance"],
            new Ir.UntilPhase(new("EndOfTurn"))));
}
