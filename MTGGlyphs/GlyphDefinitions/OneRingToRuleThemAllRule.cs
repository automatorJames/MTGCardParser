namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of One Ring to Rule Them All, held whole with what it means.</summary>
/// <exampledoc>One Ring to Rule Them All</exampledoc>
[Fallback]
public class OneRingToRuleThemAllRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["i — the ring tempts you, then each player mills cards equal to your ring-bearer's power"];

    // No cards with no ring-bearer.
    public Ir.IrNode Means => new Ir.ChapterAbility(
        [1],
        Steps(
            new Ir.KeywordAction([new("TheRingTemptsYou")]),
            new Ir.LetVariable(
                new Ir.Mill(Player(Ir.PlayerKind.EachPlayer), new Ir.Variable("X")),
                "X",
                new Ir.TotalOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([CardType.Creature], [new("RingBearer", Vocabulary: "PermanentDesignation")], YouControl)),
                    "Power"))));
}
