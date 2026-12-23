namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Primal Prayers, held whole with what it means.</summary>
/// <exampledoc>Primal Prayers</exampledoc>
[WholeLine]
public class PrimalPrayersLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may cast creature spells with mana value 3 or less by paying {e} rather than paying their mana costs. if you cast a spell this way, you may cast it as though it had flash"];

    public Ir.IrNode Means => new Ir.AlternativeCost(
        new Ir.PayEnergy(1),
        "Mana",
        Spells: new Ir.ObjectSelector(
            Ir.Quantifier.All,
            new(
                [Ir.ObjectKind.Spell],
                [CardType.Creature],
                With: [new Ir.CharacteristicBound(["ManaValue"], 3, Ir.Comparison.LessOrEqual), new Ir.CastBy(You, "Cast")])),
        AsThoughFlash: true);
}
