namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The most x can be: "x can't be greater than the number of snow lands you control".</summary>
/// <exampledoc>Winter's Chill</exampledoc>
/// <examplecapture>x can't be greater than the number of snow lands you control</examplecapture>
public class XIsAtMost : Glyph
{
    public override Nib[] Nibs => ["x can't be greater than", Prop(Limit)];

    public DynamicGlyph Limit { get; set; }
}
