namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"That doesn't share a color with a creature you control".</summary>
/// <exampledoc>Invoke Prejudice</exampledoc>
/// <examplecapture>that doesn't share a color with a creature you control</examplecapture>
[Dependent]
public class ThatDoesNotShare : Glyph
{
    public override Nib[] Nibs => [Pattern("that (?:doesn't|don't) share"), Prop(Aspect), "with", Prop(With)];

    public SharedAspect Aspect { get; set; }
    public NamesakePermanent With { get; set; }
}
