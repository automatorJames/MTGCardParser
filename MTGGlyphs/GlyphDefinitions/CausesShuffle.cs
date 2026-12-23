namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A spell or ability making a player shuffle: "a spell or ability causes a player to shuffle their library", "a spell or ability causes its controller to shuffle their library".</summary>
/// <exampledoc>Psychogenic Probe</exampledoc>
/// <examplecapture>a spell or ability causes a player to shuffle their library</examplecapture>
[Dependent]
public class CausesShuffle : Glyph
{
    public override Nib[] Nibs => ["a spell or ability causes", Prop(Player), "to shuffle their library"];


    public ShuffledPlayer Player { get; set; }
}
