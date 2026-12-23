namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of See the Truth, held whole with what it means.</summary>
/// <exampledoc>See the Truth</exampledoc>
[WholeLine]
public class SeeTheTruthLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["look at the top three cards of your library. put one of those cards into your hand and the rest on the bottom of your library in any order. if this spell was cast from anywhere other than your hand, put each of those cards into your hand instead"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    3,
                    Binding: "#1")),
            new Ir.Conditional(
                new Ir.WasCast(ThisCard, null, new("Hand", You), true),
                new Ir.ChangeZone(new Ir.Reference("#1", "each of those cards"), new("Hand", You)),
                Steps(
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "those cards"))]),
                            1),
                        new("Hand", You)),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                        new("Library", You, "Bottom", "AnyOrder"))))));
}
