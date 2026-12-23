namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Fatespinner, held whole with what it means.</summary>
/// <exampledoc>Fatespinner</exampledoc>
[WholeLine]
public class FatespinnerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each opponent's upkeep, that player chooses draw step, main phase, or combat phase. the player skips each instance of the chosen step or phase this turn"];

    // That player chooses one of three skips for this turn (the main phase is both main phases).
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", new Ir.PlayerSelector(Ir.PlayerKind.EachOpponent, Binding: "#1"))),
        new Ir.PlayerDoes(
            Player(Ir.PlayerKind.ThatPlayer),
            new Ir.ChoiceOf(
                [
                    new Ir.Skip(You, new("DrawStep", Whose: You)),
                    new Ir.Skip(You, new("MainPhase", Whose: You)),
                    new Ir.Skip(You, new("CombatPhase", Whose: You))])));
}
