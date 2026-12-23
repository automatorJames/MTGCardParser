namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A permanent still there: "it's on the battlefield".</summary>
/// <exampledoc>Stalking Yeti</exampledoc>
/// <examplecapture>it's on the battlefield</examplecapture>
[Dependent]
public class IsOnTheBattlefield : Glyph
{
    public override Nib[] Nibs => [Prop(Subject), "on the battlefield"];

    public ItIs Subject { get; set; }
}
