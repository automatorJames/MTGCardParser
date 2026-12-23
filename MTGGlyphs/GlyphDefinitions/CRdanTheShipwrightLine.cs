namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Círdan the Shipwright, held whole with what it means.</summary>
/// <exampledoc>Círdan the Shipwright</exampledoc>
[WholeLine]
public class CRdanTheShipwrightLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["secret council — whenever círdan enters or attacks, each player secretly votes for a player, then those votes are revealed. each player draws a card for each vote they received. each player who received no votes may put a permanent card from their hand onto the battlefield"];

    // Two players: a vote is for you or for your opponent.
    public Ir.IrNode Means => new Ir.LabeledAbility(
        "SecretCouncil",
        new Ir.TriggeredAbility(
            new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield", "Attacks"]),
            Steps(
                new Ir.Vote(["you", "opponent"], true),
                new Ir.Draw(You, new Ir.VoteCount("you")),
                new Ir.Draw(Player(Ir.PlayerKind.EachOpponent), new Ir.VoteCount("opponent")),
                new Ir.Conditional(
                    new Ir.CompareCount(new Ir.VoteCount("you"), Ir.Comparison.Equal, 0),
                    new Ir.PlayerDoes(
                        You,
                        new Ir.Optional(
                            new Ir.ChangeZone(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Any,
                                    new([Ir.ObjectKind.Card], [CardType.Permanent], Zone: new("Hand", You))),
                                new("Battlefield")),
                            You))),
                new Ir.Conditional(
                    new Ir.CompareCount(new Ir.VoteCount("opponent"), Ir.Comparison.Equal, 0),
                    new Ir.PlayerDoes(
                        Player(Ir.PlayerKind.EachOpponent),
                        new Ir.Optional(
                            new Ir.ChangeZone(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Any,
                                    new([Ir.ObjectKind.Card], [CardType.Permanent], Zone: new("Hand", You))),
                                new("Battlefield")),
                            You))))));
}
