namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Zoyowa Lava-Tongue, held whole with what it means.</summary>
/// <exampledoc>Zoyowa Lava-Tongue</exampledoc>
[WholeLine]
public class ZoyowaLavaTongueLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your end step, if you descended this turn, each opponent may discard a card or sacrifice a permanent of their choice. zoyowa deals 3 damage to each opponent who didn't. (you descended if a permanent card was put into your graveyard from anywhere"];

    // If you descended, the opponent discards a card or sacrifices a permanent, or takes 3 (two-player: the one opponent).
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", You)),
        new Ir.Conditional(
            new Ir.Happened(new Ir.NamedEvent("YouDescended"), "ThisTurn"),
            new Ir.UnlessPaid(
                new Ir.DealDamage(ThisCard, [new(3, Player(Ir.PlayerKind.EachOpponent))]),
                new(
                    new Ir.CostChoice(
                        [
                            new Ir.ActionCost(new Ir.Discard(You, 1)),
                            new Ir.ActionCost(
                                new Ir.Sacrifice(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Permanent]))))]),
                    Player(Ir.PlayerKind.EachOpponent)))));
}
