namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Inferno of the Star Mounts, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Inferno of the Star Mounts</exampledoc>
[Fallback]
public class InfernoOfTheStarMountsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when its power becomes 20 this way, it deals 20 damage to any target"];

    // The 20-power reflexive damage trigger is not represented.
    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.CompareCount(new Ir.CharacteristicOf(ThisCard, "Power"), Ir.Comparison.Equal, 20),
        new Ir.DealDamage(ThisCard, [new(20, new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Any])))]));
}
