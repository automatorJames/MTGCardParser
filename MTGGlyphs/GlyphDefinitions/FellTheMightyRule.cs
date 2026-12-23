namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Fell the Mighty, held whole with what it means.</summary>
/// <exampledoc>Fell the Mighty</exampledoc>
[Fallback]
public class FellTheMightyRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["destroy all creatures with power greater than target creature's power"];

    // Destroy all creatures whose power is greater than the target creature's power (Aura Gnarlid's power comparison against a target).
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Destroy(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [CardType.Creature],
                    With: [
                        new Ir.CharacteristicCompared(
                            "Power",
                            Ir.Comparison.Greater,
                            new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1"),
                            "Power")]),
                Binding: "#2")));
}
