namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Cait, Cage Brawler, held whole with what it means.</summary>
/// <exampledoc>Cait, Cage Brawler</exampledoc>
[WholeLine]
public class CaitCageBrawlerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever cait attacks, you and defending player each draw a card, then discard a card. put two +1/+1 counters on cait if you discarded the card with the greatest mana value among those cards or tied for greatest"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            new Ir.Draw(You, 1),
            new Ir.Draw(Player(Ir.PlayerKind.DefendingPlayer), 1),
            new Ir.Discard(Player(Ir.PlayerKind.EachPlayer), 1),
            new Ir.Conditional(
                new Ir.And(
                    [
                        new Ir.CompareCount(
                            new Ir.CountOf(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new([Ir.ObjectKind.Card], [Ir.AffectedThisWay.DiscardedThisWay], new(You, "Own")))),
                            Ir.Comparison.GreaterOrEqual,
                            1),
                        new Ir.CompareCount(
                            new Ir.Extreme(
                                "ManaValue",
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new([Ir.ObjectKind.Card], [Ir.AffectedThisWay.DiscardedThisWay], new(You, "Own")))),
                            Ir.Comparison.GreaterOrEqual,
                            new Ir.Extreme(
                                "ManaValue",
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new(
                                        [Ir.ObjectKind.Card],
                                        [Ir.AffectedThisWay.DiscardedThisWay],
                                        new(Player(Ir.PlayerKind.AnyOpponent), "Own")))))]),
                new Ir.PutCounters(ThisCard, new("+1/+1", 2)))));
}
