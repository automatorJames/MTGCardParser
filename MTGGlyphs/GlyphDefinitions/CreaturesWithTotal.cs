namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Attacking creatures by what they have together: "creatures with total power 6 or greater".</summary>
/// <exampledoc>Ugin's Mastery</exampledoc>
/// <examplecapture>creatures with total power 6 or greater</examplecapture>
[Dependent]
public class CreaturesWithTotal : Glyph
{
    public override Nib[] Nibs => ["creatures with total", Prop(Characteristic), Prop(Bound)];

    public Characteristic Characteristic { get; set; }

    public NumericBound Bound { get; set; }
}
