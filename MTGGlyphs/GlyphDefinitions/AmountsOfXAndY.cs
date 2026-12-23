namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What an x and a y stand for, after "where x is": "the exiled creature card's power and y is its toughness", "half the number of forests you control, rounded down, and y is half the number of forests you control, rounded up".</summary>
/// <exampledoc>Phyrexian Ingester</exampledoc>
/// <examplecapture>the exiled creature card's power and y is its toughness</examplecapture>
[Dependent]
public class AmountsOfXAndY : Glyph
{
    public override Nib[] Nibs => [Prop(X), Alt(", and y is", "and y is"), Prop(Y)];

    public OneOf<ArithmeticAmount, ScaledAmount, ScaledAmountExact, Amount> X { get; set; }
    public OneOf<ArithmeticAmount, ScaledAmount, ScaledAmountExact, Amount> Y { get; set; }
}
