namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A further limit on when an ability may be activated: "and only as a sorcery", "but only during their turn".</summary>
/// <exampledoc>Detention Vortex</exampledoc>
/// <examplecapture>and only as a sorcery</examplecapture>
[Dependent]
public class AndOnly : Glyph
{
    public override Nib[] Nibs => [Alt("and", "but"), "only", Prop(When)];

    public ActivationTiming When { get; set; }
}
