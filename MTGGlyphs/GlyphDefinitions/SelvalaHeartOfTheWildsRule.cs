namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Selvala, Heart of the Wilds, held whole with what it means.</summary>
/// <exampledoc>Selvala, Heart of the Wilds</exampledoc>
[Fallback]
public class SelvalaHeartOfTheWildsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever another creature enters, its controller may draw a card if its power is greater than each other creature's power"];

    // No other creature has as much power.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), Other: true, Binding: "#1"),
            ["EntersTheBattlefield"]),
        new Ir.Conditional(
            new Ir.CompareCount(
                new Ir.CountOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [CardType.Creature],
                            With: [
                                new Ir.Related(Ir.Relation.OtherThan, new Ir.Reference("#1", "it")),
                                new Ir.CharacteristicCompared(
                                    "Power",
                                    Ir.Comparison.GreaterOrEqual,
                                    new Ir.Reference("#1", "it"),
                                    "Power")]))),
                Ir.Comparison.Equal,
                0),
            new Ir.Optional(
                new Ir.Draw(new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "its")), 1),
                new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "its")))));
}
