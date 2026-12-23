namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Eumidian Wastewaker, held whole with what it means.</summary>
/// <exampledoc>Eumidian Wastewaker</exampledoc>
[WholeLine]
public class EumidianWastewakerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature attacks, you and defending player each discard a card or sacrifice a permanent. you draw a card for each land card put into a graveyard this way"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            new Ir.ChoiceOf(
                [
                    Steps(
                        new Ir.Discard(You, 1),
                        new Ir.Draw(
                            You,
                            new Ir.CountOf(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Those,
                                    new([Ir.ObjectKind.Card], [CardType.Land, Ir.AffectedThisWay.PutIntoAGraveyardThisWay]))))),
                    Steps(
                        new Ir.Sacrifice(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Permanent]))),
                        new Ir.Draw(
                            You,
                            new Ir.CountOf(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Those,
                                    new([Ir.ObjectKind.Card], [CardType.Land, Ir.AffectedThisWay.PutIntoAGraveyardThisWay])))))],
                Chooser: You),
            new Ir.ChoiceOf(
                [
                    Steps(
                        new Ir.Discard(Player(Ir.PlayerKind.DefendingPlayer), 1),
                        new Ir.Draw(
                            You,
                            new Ir.CountOf(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Those,
                                    new([Ir.ObjectKind.Card], [CardType.Land, Ir.AffectedThisWay.PutIntoAGraveyardThisWay]))))),
                    Steps(
                        new Ir.Sacrifice(
                            Player(Ir.PlayerKind.DefendingPlayer),
                            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Permanent]))),
                        new Ir.Draw(
                            You,
                            new Ir.CountOf(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Those,
                                    new([Ir.ObjectKind.Card], [CardType.Land, Ir.AffectedThisWay.PutIntoAGraveyardThisWay])))))],
                Chooser: Player(Ir.PlayerKind.DefendingPlayer))));
}
