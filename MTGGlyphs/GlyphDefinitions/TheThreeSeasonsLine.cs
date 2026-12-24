namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Three Seasons, held whole with what it means.</summary>
/// <exampledoc>The Three Seasons</exampledoc>
[WholeLine]
public class TheThreeSeasonsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["iii — choose three cards in each graveyard. their owners shuffle those cards into their libraries"];

    // You choose in both graveyards.
    public Ir.IrNode Means => new Ir.ChapterAbility([3], Steps([.. ThreeOf(You), .. ThreeOf(Player(Ir.PlayerKind.AnyOpponent))]));

    static IEnumerable<Ir.Effect> ThreeOf(Ir.Selector owner) =>
    [
        new Ir.ChooseCards(You, 3, new([Ir.ObjectKind.Card]), new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Graveyard", owner)))),
        new Ir.ShuffleInto(new Ir.ObjectSelector(Ir.Quantifier.Those, new()), new("Library", owner)),
    ];
}
