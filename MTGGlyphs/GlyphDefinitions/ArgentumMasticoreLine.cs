namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Argentum Masticore, held whole with what it means.</summary>
/// <exampledoc>Argentum Masticore</exampledoc>
[WholeLine]
public class ArgentumMasticoreLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, sacrifice this creature unless you discard a card. when you discard a card this way, destroy target nonland permanent an opponent controls with mana value less than or equal to the mana value of the discarded card"];

    // The reflexive trigger as WhenDone.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        Steps(
            new Ir.UnlessPaid(new Ir.Sacrifice(You, ThisCard), new(new Ir.ActionCost(new Ir.Discard(You, 1)), You)),
            new Ir.WhenDone(
                You,
                new Ir.Destroy(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new(
                            [CardType.Permanent],
                            [Not(CardType.Land)],
                            new(Player(Ir.PlayerKind.AnyOpponent)),
                            [
                                new Ir.CharacteristicBound(
                                    ["ManaValue"],
                                    new Ir.CharacteristicOf(
                                        new Ir.ObjectSelector(
                                            Ir.Quantifier.Those,
                                            new([Ir.ObjectKind.Card], [ThisWayAction.Discarded])),
                                        "ManaValue"),
                                    Ir.Comparison.LessOrEqual)]),
                        Binding: "#1")))));
}
