namespace MTGGlyphs.GlyphDefinitions;

/// <summary>An object's power and toughness, each set to an amount of its own: "its power is equal to that card's power and its toughness is equal to that card's toughness".</summary>
/// <exampledoc>Broken Visage</exampledoc>
/// <examplecapture>its power is equal to that creature's power and its toughness is equal to that creature's toughness</examplecapture>
public class PowerAndItsToughnessEqual : Glyph
{
    public override Nib[] Nibs => [Prop(Object), "power is equal to", Prop(Power), "and its toughness is equal to", Prop(Toughness)];

    public OneOf<Its, ObjectPossessive> Object { get; set; }
    public OneOf<ArithmeticAmount, ScaledAmount, ScaledAmountExact, Amount> Power { get; set; }
    public OneOf<ArithmeticAmount, ScaledAmount, ScaledAmountExact, Amount> Toughness { get; set; }
}
