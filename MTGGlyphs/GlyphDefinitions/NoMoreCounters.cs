namespace MTGGlyphs.GlyphDefinitions;

/// <summary>No counters of a kind being left: "there are no more scream counters on it".</summary>
/// <exampledoc>All Hallow's Eve</exampledoc>
/// <examplecapture>there are no more scream counters on it</examplecapture>
[Dependent]
public class NoMoreCounters : Glyph
{
    public override Nib[] Nibs => ["there are no more", Prop(Kind), "counters on", Prop(Holder)];

    public CounterType Kind { get; set; }

    public PermanentPhrase Holder { get; set; }
}
