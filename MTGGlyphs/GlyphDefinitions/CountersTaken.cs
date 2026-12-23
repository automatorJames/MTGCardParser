namespace MTGGlyphs.GlyphDefinitions;

/// <summary>How many counters the step before removed.</summary>
/// <exampledoc>Sarulf, Realm Eater</exampledoc>
/// <examplecapture>the number of counters removed this way</examplecapture>
[Dependent]
[YieldsTo(typeof(Amount))]
public class CountersTaken : Glyph
{
    public override Nib[] Nibs => ["the number of counters removed this way"];
}
