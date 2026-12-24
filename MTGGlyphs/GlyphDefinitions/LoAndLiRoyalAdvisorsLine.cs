namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Lo and Li, Royal Advisors, held whole with what it means.</summary>
/// <exampledoc>Lo and Li, Royal Advisors</exampledoc>
[WholeLine]
public class LoAndLiRoyalAdvisorsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an opponent discards a card or mills one or more cards, put a +1/+1 counter on each advisor you control"];

    // Two triggers: an opponent discarding a card, and an opponent milling (not surveilling) one or more cards, once for them all.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.TriggeredAbility(
                new Ir.PlayerEvent(Player(Ir.PlayerKind.AnyOpponent), "DiscardsACard"),
                new Ir.PutCounters(
                    new Ir.ObjectSelector(Ir.Quantifier.Each, new([CreatureType.Advisor], Controller: YouControl), Binding: "#1"),
                    new("+1/+1", 1))),
            new Ir.TriggeredAbility(
                new Ir.ObjectEvent(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Card], Controller: new(Player(Ir.PlayerKind.EachOpponent), "Own")),
                        new Ir.Special("OneOrMore"),
                        Binding: "#2"),
                    ["IsMilled"]),
                new Ir.PutCounters(
                    new Ir.ObjectSelector(Ir.Quantifier.Each, new([CreatureType.Advisor], Controller: YouControl), Binding: "#1"),
                    new("+1/+1", 1)))]);
}
