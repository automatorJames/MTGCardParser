namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"You're dealt combat damage".</summary>
/// <exampledoc>Swarmborn Giant</exampledoc>
/// <examplecapture>you're dealt combat damage</examplecapture>
[Dependent]
public class YoureDealt : Glyph
{
    public override Nib[] Nibs => ["you're dealt", Prop(Kind), "damage"];

    [Optional]
    public DamageKind? Kind { get; set; }
}
