namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Dragon-Kami Reborn, held whole with what it means.</summary>
/// <exampledoc>The Dragon-Kami Reborn // Dragon-Kami's Egg</exampledoc>
[WholeLine]
public class TheDragonKamiRebornLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["i, ii — you gain 2 life. look at the top three cards of your library. exile one of them face down with a hatching counter on it, then put the rest on the bottom of your library in any order"];

    public Ir.IrNode Means => new Ir.ChapterAbility(
        [1, 2],
        Steps(
            new Ir.GainLife(You, 2),
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    3)),
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference(null, "them"))]),
                    1),
                WithCounters: new("hatching", 1),
                Manner: "FaceDown"),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                new("Library", You, "Bottom", "AnyOrder"))));
}
