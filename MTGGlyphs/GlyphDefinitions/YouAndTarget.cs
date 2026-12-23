namespace MTGGlyphs.GlyphDefinitions;

/// <summary>You and a target, as one damage recipient: "you and any target".</summary>
/// <exampledoc>Ian the Reckless</exampledoc>
/// <examplecapture>you and any target</examplecapture>
[Dependent]
public class YouAndTarget : Glyph
{
    public override Nib[] Nibs => ["you and", Prop(Target)];

    public Target Target { get; set; }
}
