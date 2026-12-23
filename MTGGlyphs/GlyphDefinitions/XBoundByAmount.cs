namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The value of X against an amount: "x is greater than or equal to the number of cards in your library".</summary>
/// <exampledoc>Thassa's Oracle</exampledoc>
/// <examplecapture>x is greater than or equal to the number of cards in your library</examplecapture>
[Dependent]
public class XBoundByAmount : Glyph
{
    public override Nib[] Nibs => ["x is", Prop(Bound)];

    public BoundByAmount Bound { get; set; }
}
