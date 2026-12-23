namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Distended Mindbender, held whole with what it means.</summary>
/// <exampledoc>Distended Mindbender</exampledoc>
[WholeLine]
public class DistendedMindbenderLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when you cast this spell, target opponent reveals their hand. you choose from it a nonland card with mana value 3 or less and a card with mana value 4 or greater. that player discards those cards"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Cast"]),
        Steps(
            new Ir.Reveal(
                new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"),
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Card], Zone: new("Hand", new Ir.Reference("#1", "their"))))),
            new Ir.ChooseCards(
                You,
                1,
                new(
                    [Ir.ObjectKind.Card],
                    [Not(CardType.Land)],
                    With: [new Ir.CharacteristicBound(["ManaValue"], 3, Ir.Comparison.LessOrEqual)]),
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Card], Zone: new("Hand", new Ir.Reference("#1", "their"))))),
            new Ir.ChooseCards(
                You,
                1,
                new([Ir.ObjectKind.Card], With: [new Ir.CharacteristicBound(["ManaValue"], 4, Ir.Comparison.GreaterOrEqual)]),
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Card], Zone: new("Hand", new Ir.Reference("#1", "their"))))),
            new Ir.Discard(
                new Ir.Reference("#1", "that player"),
                null,
                new(
                    With: [
                        new Ir.Related(
                            Ir.Relation.Is,
                            new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Chosen])))]))));
}
