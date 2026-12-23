namespace MTGGlyphs.GlyphDefinitions;

/// <summary>An exact number of permanents: "exactly two creatures".</summary>
/// <exampledoc>Love on the Battlefield</exampledoc>
/// <examplecapture>exactly two creatures</examplecapture>
[Dependent]
public class ExactlyThatMany : Glyph
{
    public override Nib[] Nibs => ["exactly", Prop(Count), Prop(Permanents)];

    public Quantity Count { get; set; }

    public Permanents Permanents { get; set; }
}
