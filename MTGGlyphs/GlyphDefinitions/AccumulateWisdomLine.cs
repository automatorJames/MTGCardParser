namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Accumulate Wisdom, held whole with what it means.</summary>
/// <exampledoc>Accumulate Wisdom</exampledoc>
[WholeLine]
public class AccumulateWisdomLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["look at the top three cards of your library. put one of those cards into your hand and the rest on the bottom of your library in any order. put each of those cards into your hand instead if there are three or more lesson cards in your graveyard"];

    // 'instead' as if/else.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    3)),
            new Ir.Conditional(
                new Ir.CompareCount(
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([Ir.ObjectKind.Card], [CreatureType.Lesson], Zone: new("Graveyard", You)))),
                    Ir.Comparison.GreaterOrEqual,
                    3),
                new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])), new("Hand", You)),
                Steps(
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new(With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference(null, "those cards"))]),
                            1),
                        new("Hand", You)),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                        new("Library", You, "Bottom", "AnyOrder"))))));
}
