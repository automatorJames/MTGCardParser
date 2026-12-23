namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"you return four or more nontoken permanents you control this way".</summary>
/// <exampledoc>Flood of Tears</exampledoc>
/// <examplecapture>you return four or more nontoken permanents you control this way</examplecapture>
[Dependent]
public class YouReturnedMany : Glyph
{
    public override Nib[] Nibs => ["you return", Prop(Count), Prop(What), "this way"];

    public AtLeastCount Count { get; set; }

    public Permanents What { get; set; }
}
