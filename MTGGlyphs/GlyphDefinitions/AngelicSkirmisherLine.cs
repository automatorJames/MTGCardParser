namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Angelic Skirmisher, held whole with what it means.</summary>
/// <exampledoc>Angelic Skirmisher</exampledoc>
[WholeLine]
public class AngelicSkirmisherLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each combat, choose first strike, vigilance, or lifelink. creatures you control gain that ability until end of turn"];

    // One keyword chosen by its controller, given to each creature they control.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("CombatPhase", "Beginning", Player(Ir.PlayerKind.EachPlayer))),
        new Ir.Pump(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
            Duration: new Ir.UntilPhase(new("EndOfTurn")),
            ChoiceOf: [new("FirstStrike"), new("Vigilance"), new("Lifelink")]));
}
