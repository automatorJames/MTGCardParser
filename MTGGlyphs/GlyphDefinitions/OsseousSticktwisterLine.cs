namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Osseous Sticktwister, held whole with what it means.</summary>
/// <exampledoc>Osseous Sticktwister</exampledoc>
[WholeLine]
public class OsseousSticktwisterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["delirium — at the beginning of your end step, if there are four or more card types among cards in your graveyard, each opponent may sacrifice a nonland permanent of their choice or discard a card. then this creature deals damage equal to its power to each opponent who didn't sacrifice a permanent or discard a card this way"];

    // Delirium: the opponent sacrifices a nonland permanent or discards, or takes damage equal to its power.
    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Delirium",
        new Ir.TriggeredAbility(
            new Ir.PhaseEvent(new("EndStep", "Beginning", You)),
            new Ir.Conditional(
                new Ir.CompareCount(
                    new Ir.DistinctCount(
                        "CardTypes",
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Graveyard", You)))),
                    Ir.Comparison.GreaterOrEqual,
                    4),
                new Ir.UnlessPaid(
                    new Ir.DealDamage(
                        ThisCard,
                        [new(new Ir.CharacteristicOf(ThisCard, "Power"), Player(Ir.PlayerKind.EachOpponent))]),
                    new(
                        new Ir.CostChoice(
                            [
                                new Ir.ActionCost(
                                    new Ir.Sacrifice(
                                        You,
                                        new Ir.ObjectSelector(
                                            Ir.Quantifier.Any,
                                            new(
                                                [CardType.Permanent],
                                                [Not(CardType.Land)],
                                                With: [new Ir.ChosenBy(Player(Ir.PlayerKind.ThatPlayer))]),
                                            Binding: "#1"))),
                                new Ir.ActionCost(new Ir.Discard(You, 1))]),
                        Player(Ir.PlayerKind.EachOpponent))))));
}
