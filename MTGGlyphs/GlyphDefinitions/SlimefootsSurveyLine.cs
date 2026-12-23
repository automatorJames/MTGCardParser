namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Slimefoot's Survey, held whole with what it means.</summary>
/// <exampledoc>Slimefoot's Survey</exampledoc>
[WholeLine]
public class SlimefootsSurveyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["domain — search your library for up to two land cards that each have a basic land type, put them onto the battlefield tapped, then shuffle. look at the top x cards of your library, where x is the number of basic land types among lands you control. put up to one of them on top of your library and the rest on the bottom of your library in a random order"];

    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Domain",
        new Ir.SpellAbility(
            Steps(
                new Ir.SearchLibrary(
                    You,
                    "Library",
                    [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new(
                                [Ir.ObjectKind.Card],
                                [CardType.Land],
                                With: [
                                    new Ir.QualifierChoice(
                                        [LandType.Plains, LandType.Island, LandType.Swamp, LandType.Mountain, LandType.Forest])],
                                Zone: new("Library")),
                            2,
                            true)],
                    Placement: new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                        new("Battlefield"),
                        true),
                    Ending: new Ir.Shuffle()),
                new Ir.LetVariable(
                    Steps(
                        new Ir.LookAt(
                            You,
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                                new Ir.Variable("X"),
                                Binding: "#1")),
                        new Ir.ChangeZone(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(
                                    [Ir.ObjectKind.Card],
                                    With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "them"))]),
                                1,
                                true),
                            new("Library", You, "Top")),
                        new Ir.ChangeZone(
                            new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                            new("Library", You, "Bottom", "RandomOrder"))),
                    "X",
                    new Ir.DistinctCount(
                        "BasicLandTypes",
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land], Controller: YouControl)))))));
}
