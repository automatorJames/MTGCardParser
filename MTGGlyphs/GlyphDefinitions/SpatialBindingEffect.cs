namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Spatial Binding, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Spatial Binding</exampledoc>
[Dependent]
public class SpatialBindingEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["until your next upkeep, target permanent can't phase out"];

    // CantPhase: the permanent can't phase out (not at its controller's untap step either) until this ability's controller's next upkeep begins, an effect that ends on that step's beginning.
    public Ir.IrNode Means => new Ir.CantPhase(
        new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Permanent]), Binding: "#1"),
        "Out",
        new Ir.UntilPhase(new("Upkeep", Whose: You, Next: true)));
}
