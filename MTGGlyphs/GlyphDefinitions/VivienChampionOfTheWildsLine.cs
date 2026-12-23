namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Vivien, Champion of the Wilds, held whole with what it means.</summary>
/// <exampledoc>Vivien, Champion of the Wilds</exampledoc>
[WholeLine]
public class VivienChampionOfTheWildsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[−2]: look at the top three cards of your library. exile one face down and put the rest on the bottom of your library in any order. for as long as it remains exiled, you may cast it if it's a creature spell"];

    // One of three exiled face down, castable while exiled if a creature.
    public Ir.IrNode Means => new Ir.LoyaltyAbility(
        -2,
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    3)),
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [
                                new Ir.Related(
                                    Ir.Relation.Among,
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.Count,
                                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                                        3))]),
                        1,
                        Binding: "#1")]),
            new Ir.Exile(new Ir.Reference("#1", "it"), Manner: "FaceDown"),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    2),
                new("Library", You, "Bottom", "AnyOrder")),
            new Ir.Conditional(
                new Ir.IsKind(new Ir.Reference("#1", "it"), [CardType.Creature]),
                new Ir.PlayCard(
                    You,
                    new Ir.Reference("#1", "it"),
                    Duration: new Ir.While(new Ir.Did(new Ir.Remains(new Ir.Reference("#1", "it"), "Exiled")))))));
}
