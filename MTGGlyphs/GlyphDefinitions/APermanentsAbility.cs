namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"a permanent's ability": an ability of any permanent.</summary>
/// <exampledoc>Trickbind</exampledoc>
/// <examplecapture>a permanent's ability</examplecapture>
[Dependent]
public class APermanentsAbility : Glyph
{
    public override Nib[] Nibs => [Prop(Permanent), "'s ability"];

    public IndefinitePermanent Permanent { get; set; }
}
