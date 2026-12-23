namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Permanents a player owns that the others control: "permanents you own that your opponents control".</summary>
/// <exampledoc>Zedruu the Greathearted</exampledoc>
/// <examplecapture>permanents you own that your opponents control</examplecapture>
[Dependent]
public class YoursTheyControl : Glyph
{
    public override Nib[] Nibs => [Plural(Prop(Kind)), "you own that your opponents control"];

    public PermanentKind Kind { get; set; }
}
