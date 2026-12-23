namespace MTGGlyphs.GlyphDefinitions;

/// <summary>An amount a mana value or a power is held against, told by what was just done or by the counters there are.</summary>
/// <exampledoc>Sarulf, Realm Eater</exampledoc>
/// <examplecapture>the number of counters removed this way</examplecapture>
[Dependent]
[YieldsTo(typeof(Amount))]
public class AmountDone : GlyphOneOf
{
    public OfHandled OfHandled { get; set; }
    public CountersAmong CountersAmong { get; set; }
    public CountersTaken CountersTaken { get; set; }
}
