namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Reality Twist, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Reality Twist</exampledoc>
[Fallback]
public class RealityTwistRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if tapped for mana, plains produce {r}, swamps produce {g}, mountains produce {w}, and forests produce {b} instead of any other type"];

    // One production change per basic land type; a land of two of the types makes either color (its tapper picks the order).
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.ManaProductionChange(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([LandType.Plains]), Binding: "#1"),
                    Instead: "{r}")),
            new Ir.StaticAbility(
                new Ir.ManaProductionChange(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([LandType.Swamp]), Binding: "#1"),
                    Instead: "{g}")),
            new Ir.StaticAbility(
                new Ir.ManaProductionChange(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([LandType.Mountain]), Binding: "#1"),
                    Instead: "{w}")),
            new Ir.StaticAbility(
                new Ir.ManaProductionChange(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([LandType.Forest]), Binding: "#1"),
                    Instead: "{b}"))]);
}
