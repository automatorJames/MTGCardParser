namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Nissa of Shadowed Boughs, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Nissa of Shadowed Boughs</exampledoc>
/// <examplecapture>you may put a creature card with mana value less than or equal to the number of lands you control onto the battlefield from your hand or graveyard with two +1/+1 counters on it</examplecapture>
[Dependent]
public class NissaOfShadowedBoughsEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may put a creature card with mana value less than or equal to the number of lands you control onto the battlefield from your hand or graveyard with two +1/+1 counters on it"];

    public Ir.IrNode Means => new Ir.Optional(
        new Ir.ChangeZone(
            new Ir.Union(
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Creature],
                            With: [
                                new Ir.CharacteristicBound(
                                    ["ManaValue"],
                                    new Ir.CountOf(
                                        new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land], Controller: YouControl))),
                                    Ir.Comparison.LessOrEqual)],
                            Zone: new("Hand", You)),
                        1),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Creature],
                            With: [
                                new Ir.CharacteristicBound(
                                    ["ManaValue"],
                                    new Ir.CountOf(
                                        new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land], Controller: YouControl))),
                                    Ir.Comparison.LessOrEqual)],
                            Zone: new("Graveyard", You)),
                        1)],
                Ir.Connective.Or),
            new("Battlefield"),
            With: [new Ir.PutCounters(new Ir.Reference(null, "it"), new("+1/+1", 2))]),
        You);
}
