namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Wernog, Rider's Chaplain, held whole with what it means.</summary>
/// <exampledoc>Wernog, Rider's Chaplain</exampledoc>
[WholeLine]
public class WernogRidersChaplainLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when ", Nib.This, " enters or leaves the battlefield, each opponent may investigate. each opponent who doesn't loses 1 life. you investigate x times, where x is one plus the number of opponents who investigated this way"];

    // One opponent: twice if they did, once if not.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.EitherEvent(
            [new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]), new Ir.ObjectEvent(ThisCard, ["LeavesTheBattlefield"])]),
        Steps(
            new Ir.PlayerDoes(
                Player(Ir.PlayerKind.EachOpponent),
                new Ir.Optional(new Ir.KeywordAction([new("Investigate")]), Player(Ir.PlayerKind.ThatPlayer))),
            new Ir.Conditional(
                new Ir.OutcomeCondition(Player(Ir.PlayerKind.EachOpponent), "Did"),
                Steps(new Ir.KeywordAction([new("Investigate")]), new Ir.KeywordAction([new("Investigate")])),
                Steps(new Ir.LoseLife(Player(Ir.PlayerKind.EachOpponent), 1), new Ir.KeywordAction([new("Investigate")])))));
}
