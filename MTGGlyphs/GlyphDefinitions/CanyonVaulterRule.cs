namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Canyon Vaulter, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Canyon Vaulter</exampledoc>
[Fallback]
public class CanyonVaulterRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature saddles a mount or crews a vehicle during your main phase, that mount or vehicle gains flying until end of turn"];

    // Gearshift Ace's form with saddling beside crewing, in its controller's main phase.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["SaddlesAMount", "CrewsAVehicle"], While: new Ir.ItsPhase(new("MainPhase", Whose: You))),
        new Ir.Pump(
            new Ir.Reference(null, "that vehicle"),
            Keywords: [new("Flying")],
            Duration: new Ir.UntilPhase(new("EndOfTurn"))));
}
