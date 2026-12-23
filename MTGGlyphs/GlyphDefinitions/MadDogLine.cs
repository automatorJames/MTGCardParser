namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mad Dog, held whole with what it means.</summary>
/// <exampledoc>Mad Dog</exampledoc>
[WholeLine]
public class MadDogLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your end step, if this creature didn't attack or come under your control this turn, sacrifice it"];

    // Erg Raiders' two conditions.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", You)),
        new Ir.Conditional(
            new Ir.Not(new Ir.Happened(new Ir.ObjectEvent(ThisCard, ["EnteredUnderYourControl"]), "ThisTurn")),
            new Ir.Sacrifice(You, ThisCard)),
        new Ir.Happened(new Ir.ObjectEvent(ThisCard, ["DidntAttack"]), "ThisTurn"));
}
