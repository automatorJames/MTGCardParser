namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Three Seasons, held whole with what it means.</summary>
/// <exampledoc>The Three Seasons</exampledoc>
[WholeLine]
public class TheThreeSeasonsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["iii — choose three cards in each graveyard. their owners shuffle those cards into their libraries"];

    // For each player, choose three cards in their graveyard and shuffle them into their library.
    public Ir.IrNode Means => new Ir.ChapterAbility(
        [3],
        new Ir.PlayerDoes(
            Player(Ir.PlayerKind.EachPlayer),
            Steps(
                new Ir.ChooseCards(
                    You,
                    3,
                    new([Ir.ObjectKind.Card]),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([Ir.ObjectKind.Card], Zone: new("Graveyard", Player(Ir.PlayerKind.ThatPlayer))))),
                new Ir.ShuffleInto(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new()),
                    new("Library", Player(Ir.PlayerKind.ThatPlayer))))));
}
