namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of The Ninth Doctor, held whole with what it means.</summary>
/// <exampledoc>The Ninth Doctor</exampledoc>
[Fallback]
public class TheNinthDoctorRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["into the tardis — whenever ", Nib.This, " becomes untapped during your untap step, you get an additional upkeep step after this step"];

    // Untapped during your untap step.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["BecomesUntapped"], While: new Ir.ItsPhase(new("UntapStep", Whose: You))),
        new Ir.AdditionalPhase("Upkeep", Count: "One", After: true));
}
