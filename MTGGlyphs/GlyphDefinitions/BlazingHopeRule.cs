namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Blazing Hope, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Blazing Hope</exampledoc>
[TokenizationOrder(-9)]
public class BlazingHopeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile target creature with power greater than or equal to your life total"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Exile(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new(
                    [CardType.Creature],
                    With: [new Ir.CharacteristicBound(["Power"], new Ir.LifeTotal(You), Ir.Comparison.GreaterOrEqual)]),
                Binding: "#1")));
}
