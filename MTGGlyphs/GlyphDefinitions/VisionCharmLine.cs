namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Vision Charm, held whole with what it means.</summary>
/// <exampledoc>Vision Charm</exampledoc>
[WholeLine]
public class VisionCharmLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• choose a land type and a basic land type. each land of the first chosen type becomes the second chosen type until end of turn"];

    // The two land types in order (Interpreter.Choose); each land of the first becomes the second until end of turn, replacing its land types (305.7).
    public Ir.IrNode Means => new Ir.Mode(
        Steps(
            new Ir.ChooseEffect(You, ["LandType", "BasicLandType"]),
            new Ir.BecomesAspect(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Land], With: [new Ir.OfChosen("OfTheFirstChosenType")]),
                    Binding: "#2"),
                [new("SecondChosenType", "TypeDesignation")],
                Duration: new Ir.UntilPhase(new("EndOfTurn")),
                Verb: "Becomes")));
}
