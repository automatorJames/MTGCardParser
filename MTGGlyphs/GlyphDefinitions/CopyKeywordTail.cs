namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Keywords the copies have in addition to their changed characteristics.</summary>
/// <exampledoc>Astral Dragon</exampledoc>
/// <examplecapture>, and they have flying</examplecapture>
[Dependent]
public class CopyKeywordTail : Glyph
{
    public override Nib[] Nibs => [Alt(", and they", "and they", ", and it", "and it", ", and he", "and he", ", and she", "and she", "and"), Prop(Has)];

    public CopyHasKeywords Has { get; set; }
}
