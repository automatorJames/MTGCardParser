namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Signal the Clans, held whole with what it means.</summary>
/// <exampledoc>Signal the Clans</exampledoc>
[WholeLine]
public class SignalTheClansLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["search your library for three creature cards and reveal them. if you reveal three cards with different names, choose one of them at random and put that card into your hand. shuffle the rest into your library"];

    // Search library for 3 creature cards; if 3 with different names, put 1 at random into hand and shuffle the rest into library.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.SearchLibrary(
            You,
            "Library",
            [new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Creature]), 3)],
            true,
            new Ir.Conditional(
                new Ir.And(
                    [
                        new Ir.CompareCount(
                            new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card]))),
                            Ir.Comparison.Equal,
                            3),
                        new Ir.ObjectIs(
                            new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])),
                            [new("DistinctNames", "CardAspect")],
                            Tense: "Is")]),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [Ir.ObjectKind.Card],
                            [Ir.Manner.AtRandom],
                            With: [
                                new Ir.Related(
                                    Ir.Relation.Among,
                                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])))])),
                    new("Hand", You)))));
}
