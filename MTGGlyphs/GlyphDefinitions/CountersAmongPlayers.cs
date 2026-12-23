namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Counters all players have: "rad counters among players".</summary>
/// <exampledoc>Vault 12: The Necropolis</exampledoc>
/// <examplecapture>rad counters among players</examplecapture>
[Dependent]
public class CountersAmongPlayers : Glyph
{
    public override Nib[] Nibs => [Prop(Kind), Plural("counter"), "among players"];

    [Optional]
    public CounterType? Kind { get; set; }
}
