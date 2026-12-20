namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Whether you have a Ring-bearer: "you control a ring-bearer", "you don't control a ring-bearer".</summary>
/// <exampledoc>Dúnedain Rangers</exampledoc>
/// <examplecapture>you don't control a ring-bearer</examplecapture>
public class ControlRingBearer : Glyph
{
    public override Nib[] Nibs => ["you", Prop(Dont), "control a ring-bearer"];

    [Optional]
    [RegexPattern("don't")]
    public bool? Dont { get; set; }
}
