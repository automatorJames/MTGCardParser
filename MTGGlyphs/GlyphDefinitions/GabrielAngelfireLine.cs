namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Gabriel Angelfire, held whole with what it means.</summary>
/// <exampledoc>Gabriel Angelfire</exampledoc>
[WholeLine]
public class GabrielAngelfireLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, choose flying, first strike, trample, or rampage 3. ", Nib.This, " gains that ability until your next upkeep. (whenever a creature with rampage 3 becomes blocked, it gets +3/+3 until end of turn for each creature blocking it beyond the first"];

    // Choose flying, first strike, trample or rampage 3 as the trigger resolves; it gains that until your next upkeep.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        new Ir.Pump(
            ThisCard,
            Keywords: [],
            Duration: new Ir.UntilPhase(new("Upkeep", Whose: You, Next: true)),
            ChoiceOf: [new("Flying"), new("First strike"), new("Trample"), new("Rampage", 3)]));
}
