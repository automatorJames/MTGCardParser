namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Reckless Velocitaur, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Reckless Velocitaur</exampledoc>
[Fallback]
public class RecklessVelocitaurRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature saddles a mount or crews a vehicle during your main phase, that mount or vehicle gets +2/+0 and gains trample until end of turn"];

    // Gearshift Ace's form with saddling beside crewing, in its controller's main phase.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["SaddlesAMount", "CrewsAVehicle"], While: new Ir.ItsPhase(new("MainPhase", Whose: You))),
        new Ir.Pump(new Ir.Reference(null, "that vehicle"), 2, 0, [new("Trample")], Duration: new Ir.UntilPhase(new("EndOfTurn"))));
}
