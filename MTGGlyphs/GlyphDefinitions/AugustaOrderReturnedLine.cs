namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Augusta, Order Returned, held whole with what it means.</summary>
/// <exampledoc>Augusta, Order Returned</exampledoc>
[WholeLine]
public class AugustaOrderReturnedLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever augusta attacks, each player exiles a card from their graveyard. when one or more nonland cards are exiled this way, put that many +1/+1 counters on target attacking creature"];

    // The nonland cards among those exiled.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            new Ir.PlayerDoes(
                Player(Ir.PlayerKind.EachPlayer),
                new Ir.Exile(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Card], Zone: new("Graveyard", Player(Ir.PlayerKind.ThatPlayer)))))),
            new Ir.WhenDone(
                You,
                new Ir.PutCounters(
                    new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], [CombatState.Attacking])),
                    new("+1/+1", new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card]))))),
                new Ir.WasAffectedThisWay(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [Not(CardType.Land)])),
                    "Exiled"))));
}
