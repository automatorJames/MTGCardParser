namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Left alone by the effect just described: "not chosen this way", "that weren't chosen this way".</summary>
/// <exampledoc>Consuming Tide</exampledoc>
/// <examplecapture>not chosen this way</examplecapture>
[Dependent]
public class NotThisWay : Glyph
{
    public override Nib[] Nibs => [Alt("not", "that weren't", "that wasn't"), Prop(Action), "this way", Prop(ByAnyone)];

    public ThisWayAction Action { get; set; }

    [RegexPattern("by any player")]
    public bool ByAnyone { get; set; }
}
