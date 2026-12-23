namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"black and/or red sources": sources of either of two colors.</summary>
/// <exampledoc>Surge of Salvation</exampledoc>
/// <examplecapture>black and/or red sources</examplecapture>
[Dependent]
public class SourcesOfColors : Glyph
{
    public override Nib[] Nibs => [Prop(Colors), "sources"];

    public ColorsAndOr Colors { get; set; }
}
