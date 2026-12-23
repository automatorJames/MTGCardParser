namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A counter of a kind having been put on something of yours in the turn: "a +1/+1 counter was put on a permanent under your control this turn".</summary>
/// <exampledoc>Fairgrounds Trumpeter</exampledoc>
/// <examplecapture>a +1/+1 counter was put on a permanent under your control this turn</examplecapture>
[Dependent]
public class CounterPutOnYours : Glyph
{
    public override Nib[] Nibs => [Prop(Counters), "was put on", Prop(Holder), "under your control this turn"];

    public Counters Counters { get; set; }

    public IndefinitePermanent Holder { get; set; }
}
