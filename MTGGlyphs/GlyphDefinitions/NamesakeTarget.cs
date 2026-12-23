namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A target whose name something else is to have: "target nontoken creature".</summary>
/// <exampledoc>Bifurcate</exampledoc>
/// <examplecapture>target nontoken creature</examplecapture>
[Dependent]
[Referent]
public class NamesakeTarget : Glyph
{
    public override Nib[] Nibs => ["target", Prop(Qualifier), Prop(Kind), Prop(Controller)];

    [Optional]
    public TargetQualifier Qualifier { get; set; }

    public PermanentKind Kind { get; set; }

    [Optional]
    public ControlledBy Controller { get; set; }
}
