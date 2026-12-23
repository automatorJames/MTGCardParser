namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Gilt-Leaf Winnower, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Gilt-Leaf Winnower</exampledoc>
[Dependent]
public class GiltLeafWinnowerEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may destroy target non-elf creature whose power and toughness aren't equal"];

    public Ir.IrNode Means => new Ir.Optional(
        new Ir.Destroy(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new(
                    [CardType.Creature],
                    [Not(CreatureType.Elf)],
                    With: [
                        new Ir.Satisfying(
                            new Ir.Not(
                                new Ir.CompareCount(
                                    new Ir.CharacteristicOf(new Ir.Reference(null, "who"), "Power"),
                                    Ir.Comparison.Equal,
                                    new Ir.CharacteristicOf(new Ir.Reference(null, "who"), "Toughness"))))]),
                Binding: "#1")),
        You);
}
