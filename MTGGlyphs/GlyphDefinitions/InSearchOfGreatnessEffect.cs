namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of In Search of Greatness, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>In Search of Greatness</exampledoc>
/// <examplecapture>you may cast a permanent spell from your hand with mana value equal to 1 plus the greatest mana value among other permanents you control without paying its mana cost</examplecapture>
[Dependent]
public class InSearchOfGreatnessEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may cast a permanent spell from your hand with mana value equal to 1 plus the greatest mana value among other permanents you control without paying its mana cost"];

    public Ir.IrNode Means => new Ir.Optional(
        new Ir.PlayCard(
            You,
            new Ir.ObjectSelector(
                Ir.Quantifier.Count,
                new(
                    [Ir.ObjectKind.Card],
                    [CardType.Permanent],
                    With: [
                        new Ir.CharacteristicBound(
                            ["ManaValue"],
                            new Ir.Arithmetic(
                                1,
                                "Plus",
                                new Ir.Extreme(
                                    "ManaValue",
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new([CardType.Permanent], Controller: YouControl),
                                        Other: true))),
                            Ir.Comparison.Equal)],
                    Zone: new("Hand", You)),
                1),
            Free: true),
        You);
}
