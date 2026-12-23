namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Search the City, held whole with what it means.</summary>
/// <exampledoc>Search the City</exampledoc>
[WholeLine]
public class SearchTheCityLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you play a card with the same name as one of the exiled cards, you may put one of those cards with that name into its owner's hand. then if there are no cards exiled with this enchantment, sacrifice it. if you do, take an extra turn after this one"];

    // Whenever you play a card (a land played or a spell cast) with the same name as a card exiled with this enchantment, you may put one of those cards with that name into your hand; then if none are left exiled with it, sacrifice it, and if you do, take an extra turn. The trigger's filter is judged in a context (Triggers.JudgingPlayed), so the comparison with the exiled cards reads them.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.EffectEvent(
            new Ir.PlayCard(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new(
                        [Ir.ObjectKind.Card],
                        With: [
                            new Ir.SharesCharacteristic(
                                "Name",
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Any,
                                    new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)])))])))),
        Steps(
            new Ir.Optional(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [
                                new Ir.Related(Ir.Relation.ExiledWith, ThisCard),
                                new Ir.SharesCharacteristic("Name", new Ir.ObjectSelector(Ir.Quantifier.Those, new()))]),
                        1),
                    new("Hand")),
                You),
            new Ir.Conditional(
                new Ir.CountCondition(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)])),
                    Ir.Comparison.Equal,
                    0),
                Steps(
                    new Ir.Sacrifice(You, ThisCard),
                    new Ir.Conditional(new Ir.OutcomeCondition(You, "Did"), new Ir.ExtraTurn(You, true))))));
}
