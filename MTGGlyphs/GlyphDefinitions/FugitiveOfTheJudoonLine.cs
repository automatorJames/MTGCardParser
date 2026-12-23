namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Fugitive of the Judoon, held whole with what it means.</summary>
/// <exampledoc>Fugitive of the Judoon</exampledoc>
[WholeLine]
public class FugitiveOfTheJudoonLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["iii — you may exile a human you control and an artifact you control. if you do, search your library for a doctor card, put it onto the battlefield, then shuffle"];

    // Both or neither.
    public Ir.IrNode Means => new Ir.ChapterAbility(
        [3],
        new Ir.Conditional(
            new Ir.And(
                [
                    new Ir.Controls(
                        You,
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([CreatureType.Human], Controller: YouControl))),
                    new Ir.Controls(
                        You,
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Artifact], Controller: YouControl))),
                    new Ir.CompareCount(
                        new Ir.Arithmetic(
                            new Ir.CountOf(
                                new Ir.ObjectSelector(Ir.Quantifier.All, new([CreatureType.Human], Controller: YouControl))),
                            "Plus",
                            new Ir.CountOf(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new([CardType.Artifact], [Not(CreatureType.Human)], YouControl)))),
                        Ir.Comparison.GreaterOrEqual,
                        2)]),
            Steps(
                new Ir.Optional(
                    Steps(
                        new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Any, new([CreatureType.Human], Controller: YouControl))),
                        new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Artifact], Controller: YouControl)))),
                    You),
                new Ir.Conditional(
                    new Ir.OutcomeCondition(You, "Did"),
                    new Ir.SearchLibrary(
                        You,
                        "Library",
                        [
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new([Ir.ObjectKind.Card], [CreatureType.Doctor], Zone: new("Library")))],
                        Placement: new Ir.ChangeZone(
                            new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                            new("Battlefield")),
                        Ending: new Ir.Shuffle())))));
}
