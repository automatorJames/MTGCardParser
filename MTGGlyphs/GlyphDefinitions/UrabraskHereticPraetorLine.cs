namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Urabrask, Heretic Praetor, held whole with what it means.</summary>
/// <exampledoc>Urabrask, Heretic Praetor</exampledoc>
[WholeLine]
public class UrabraskHereticPraetorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each opponent's upkeep, the next time they would draw a card this turn, instead they exile the top card of their library. they may play it this turn"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", Player(Ir.PlayerKind.EachOpponent))),
        new Ir.Replacement(
            new Ir.WouldHappen(Player(Ir.PlayerKind.ThatPlayer), new Ir.Draw(Player(Ir.PlayerKind.ThatPlayer), 1)),
            new Ir.Instead(
                Steps(
                    new Ir.Exile(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", Player(Ir.PlayerKind.ThatPlayer))),
                            1)),
                    new Ir.Optional(
                        new Ir.PlayCard(
                            Player(Ir.PlayerKind.ThatPlayer),
                            new Ir.ObjectSelector(Ir.Quantifier.Those, new()),
                            Duration: new Ir.ThisTurn()),
                        Player(Ir.PlayerKind.ThatPlayer)))),
            new Ir.ThisTurn(),
            true));
}
