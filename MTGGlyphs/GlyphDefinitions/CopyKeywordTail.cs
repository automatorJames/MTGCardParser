namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Keywords the copies have in addition to their changed characteristics.</summary>
/// <exampledoc>Astral Dragon</exampledoc>
/// <examplecapture>, and they have flying</examplecapture>
[Dependent]
public class CopyKeywordTail : Glyph
{
    public override Nib[] Nibs => [Alt(", and they have", "and they have"), Prop(Keywords)];

    public OneOf<ManyOf<Keyword>, Keyword?> Keywords { get; set; }
}
