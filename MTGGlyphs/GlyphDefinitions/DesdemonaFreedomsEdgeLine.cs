namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Desdemona, Freedom's Edge, held whole with what it means.</summary>
/// <exampledoc>Desdemona, Freedom's Edge</exampledoc>
[WholeLine]
public class DesdemonaFreedomsEdgeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever desdemona attacks, target creature card in your graveyard that's an artifact or that has mana value 3 or less gains escape until end of turn. the escape cost is equal to its mana cost plus exile two other cards from your graveyard. (you may cast it from your graveyard for its escape cost this turn"];

    // Shared target for artifact creature or creature with mana value at most three. Escape exiles two other cards.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        new Ir.Pump(
            new Ir.Union(
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Card], [CardType.Creature, CardType.Artifact], Zone: new("Graveyard", You)),
                        Binding: "#1"),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Creature],
                            With: [new Ir.CharacteristicBound(["ManaValue"], 3, Ir.Comparison.LessOrEqual)],
                            Zone: new("Graveyard", You)),
                        Binding: "#1")],
                Ir.Connective.Or),
            Keywords: [
                new(
                    "Escape",
                    Cost: new Ir.CompoundCost(
                        [
                            new Ir.PayManaCostOf(ThisCard),
                            new Ir.ActionCost(
                                new Ir.Exile(
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.Count,
                                        new([Ir.ObjectKind.Card], Zone: new("Graveyard", You)),
                                        2,
                                        Other: true)))]))],
            Duration: new Ir.UntilPhase(new("EndOfTurn"))));
}
