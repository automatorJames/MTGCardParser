namespace MTGGlyphs.GlyphDefinitions;

/// <summary>How many counters there are on a group of permanents: "the number of counters among permanents you control".</summary>
/// <exampledoc>Dimension X Pizzasaur</exampledoc>
/// <examplecapture>the number of counters among permanents you control</examplecapture>
[Dependent]
[YieldsTo(typeof(Amount))]
public class CountersAmong : Glyph
{
    public override Nib[] Nibs => ["the number of", Prop(Kind), "counters among", Prop(On), Prop(Controller)];

    [Optional]
    public CounterType? Kind { get; set; }

    public PluralKind On { get; set; }

    public ControlledBy Controller { get; set; }
}
