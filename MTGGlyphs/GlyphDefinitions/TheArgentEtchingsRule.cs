namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of The Argent Etchings, held whole with what it means.</summary>
/// <exampledoc>The Argent Etchings</exampledoc>
[Fallback]
public class TheArgentEtchingsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["i — incubate 2 five times, then transform all incubator tokens you control"];

    // Incubate 2 five times, then transform your incubator tokens.
    public Ir.IrNode Means => new Ir.ChapterAbility(
        [1],
        Steps(
            new Ir.ForEachOf(new Ir.KeywordAction([new("Incubate", 2)]), 5),
            new Ir.Transform(
                new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Token], [CreatureType.Incubator], YouControl)))));
}
