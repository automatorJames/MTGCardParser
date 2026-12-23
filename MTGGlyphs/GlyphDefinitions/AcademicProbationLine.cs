namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Academic Probation, held whole with what it means.</summary>
/// <exampledoc>Academic Probation</exampledoc>
[WholeLine]
public class AcademicProbationLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• choose a nonland card name. opponents can't cast spells with the chosen name until your next turn"];

    public Ir.IrNode Means => new Ir.Mode(
        Steps(
            new Ir.ChooseEffect(You, ["NonlandCardName"]),
            new Ir.CantPlay(
                Player(Ir.PlayerKind.YourOpponents),
                "Cast",
                new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell], With: [new Ir.OfChosen("Name")])),
                Duration: new Ir.UntilPhase(new("YourNextTurn")))));
}
