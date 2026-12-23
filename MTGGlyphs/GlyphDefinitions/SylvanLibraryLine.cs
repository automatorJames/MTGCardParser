namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sylvan Library, held whole with what it means.</summary>
/// <exampledoc>Sylvan Library</exampledoc>
[WholeLine]
public class SylvanLibraryLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your draw step, you may draw two additional cards. if you do, choose two cards in your hand drawn this turn. for each of those cards, pay 4 life or put the card on top of your library"];

    // Cards drawn this turn are those in hand by a draw this turn (History DrawnThisTurn); each chosen goes on top unless 4 life is paid for it.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("DrawStep", "Beginning", You)),
        Steps(
            new Ir.Optional(new Ir.Draw(You, 2, Additional: true), You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                Steps(
                    new Ir.ChooseCards(
                        You,
                        2,
                        new([Ir.ObjectKind.Card], [new("DrawnThisTurn", Vocabulary: "History")]),
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Hand", You)))),
                    new Ir.ForEachOf(
                        new Ir.UnlessPaid(
                            new Ir.ChangeZone(new Ir.Reference(null, "it"), new("Library", You, "Top")),
                            new(new Ir.PayLife(4), You)),
                        new Ir.CountOf(new Ir.Reference(null, "those cards")))))));
}
