namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A player getting a measured number of counters: "each opponent gets a number of rad counters equal to its power". The measured sibling of <see cref="GetsCounters"/>.</summary>
/// <exampledoc>Feral Ghoul</exampledoc>
/// <examplecapture>gets a number of rad counters equal to its power</examplecapture>
[Dependent]
public class GetsCountersEqualTo : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => [Pattern("gets?"), "a number of", Prop(Kind), "counters", Prop(Count)];

    public CounterType Kind { get; set; }
    public EqualTo Count { get; set; }
}
