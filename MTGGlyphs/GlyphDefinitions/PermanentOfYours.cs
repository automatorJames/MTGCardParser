namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Some permanent that was yours: "a noncreature permanent under your control", "a permanent you controlled".</summary>
/// <exampledoc>Cobra Trap</exampledoc>
/// <examplecapture>a noncreature permanent under your control</examplecapture>
[Dependent]
public class PermanentOfYours : Glyph
{
    public override Nib[] Nibs => [Pattern("an?"), Prop(Qualifiers), Prop(Kind), Alt("under your control", "you controlled")];

    [Optional]
    public QualifierWords Qualifiers { get; set; }
    public TargetKind Kind { get; set; }
}
