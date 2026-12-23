namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Fourteenth Doctor, held whole with what it means.</summary>
/// <exampledoc>The Fourteenth Doctor</exampledoc>
[WholeLine]
public class TheFourteenthDoctorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may have ", Nib.This, " enter as a copy of a doctor card in your graveyard that was put there from your library this turn. if you do, it gains haste until end of turn"];

    public Ir.IrNode Means => new Ir.EffectLine(
        new Ir.Optional(
            new Ir.BecomeCopy(
                ThisCard,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new(
                        [Ir.ObjectKind.Card],
                        [CreatureType.Doctor],
                        With: [new Ir.Satisfying(new Ir.Happened(new Ir.ObjectEvent(null, ["PutThereFromTheLibrary"]), "ThisTurn"))],
                        Zone: new("Graveyard", You))),
                "EntersAs",
                Exceptions: [
                    new Ir.Pump(
                        new Ir.Reference(null, "it"),
                        Keywords: [new("Haste")],
                        Duration: new Ir.UntilPhase(new("EndOfTurn")))]),
            You));
}
