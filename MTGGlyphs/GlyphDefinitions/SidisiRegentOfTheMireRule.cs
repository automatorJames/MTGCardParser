namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Sidisi, Regent of the Mire, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Sidisi, Regent of the Mire</exampledoc>
[Fallback]
public class SidisiRegentOfTheMireRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}, sacrifice a creature you control with mana value x other than sidisi: return target creature card with mana value x plus 1 from your graveyard to the battlefield"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [
            new Ir.TapSelf(),
            new Ir.ActionCost(
                new Ir.Sacrifice(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [CardType.Creature],
                            Controller: YouControl,
                            With: [
                                new Ir.CharacteristicBound(["ManaValue"], new Ir.Variable("X"), Ir.Comparison.Equal),
                                new Ir.Related(Ir.Relation.OtherThan, ThisCard)]))))],
        new Ir.ChangeZone(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new(
                    [Ir.ObjectKind.Card],
                    [CardType.Creature],
                    With: [
                        new Ir.CharacteristicBound(
                            ["ManaValue"],
                            new Ir.Arithmetic(new Ir.Variable("X"), "Plus", 1),
                            Ir.Comparison.Equal)],
                    Zone: new("Graveyard", You)),
                Binding: "#1"),
            new("Battlefield")));
}
