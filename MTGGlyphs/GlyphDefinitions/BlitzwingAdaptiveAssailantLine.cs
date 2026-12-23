namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Blitzwing, Adaptive Assailant, held whole with what it means.</summary>
/// <exampledoc>Blitzwing, Adaptive Assailant</exampledoc>
[WholeLine]
public class BlitzwingAdaptiveAssailantLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of combat on your turn, choose flying or indestructible at random. blitzwing gains that ability until end of turn"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("CombatPhase", "Beginning", You)),
        new Ir.ChoiceOf(
            [
                new Ir.Pump(ThisCard, Keywords: [new("Flying")], Duration: new Ir.UntilPhase(new("EndOfTurn"))),
                new Ir.Pump(ThisCard, Keywords: [new("Indestructible")], Duration: new Ir.UntilPhase(new("EndOfTurn")))],
            "AtRandom"));
}
