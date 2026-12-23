namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Trial of a Time Lord, held whole with what it means.</summary>
/// <exampledoc>Trial of a Time Lord</exampledoc>
[Fallback]
public class TrialOfATimeLordRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if guilty gets more votes, the owner of each card exiled with this saga puts that card on the bottom of their library"];

    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.VoteWon("guilty"),
        new Ir.ChangeZone(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)], Zone: new("Exile"))),
            new("Library", Player(Ir.PlayerKind.OwnerOf), "Bottom")));
}
