namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Erg Raiders, held whole with what it means.</summary>
/// <exampledoc>Erg Raiders</exampledoc>
[WholeLine]
public class ErgRaidersLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your end step, if this creature didn't attack this turn, it deals 2 damage to you unless it came under your control this turn"];

    // "came under your control" is read as entered under your control.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", You)),
        new Ir.Conditional(
            new Ir.Not(new Ir.Happened(new Ir.ObjectEvent(ThisCard, ["EnteredUnderYourControl"]), "ThisTurn")),
            new Ir.DealDamage(ThisCard, [new(2, You)])),
        new Ir.Happened(new Ir.ObjectEvent(ThisCard, ["DidntAttack"]), "ThisTurn"));
}
