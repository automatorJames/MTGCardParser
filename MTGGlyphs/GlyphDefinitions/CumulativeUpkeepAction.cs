namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Cumulative upkeep paid by doing something: "cumulative upkeep—add {r}", "cumulative upkeep—an opponent gains 1 life".</summary>
/// <exampledoc>Braid of Fire</exampledoc>
/// <examplecapture>cumulative upkeep—add {r}</examplecapture>
[Dependent]
public class CumulativeUpkeepAction : Glyph
{
    public override Joiner Joiner => Joiner.None;

    public override Nib[] Nibs => ["cumulative upkeep—", Prop(Action)];

    [TypeFilter(typeof(IPredicate))]
    public DynamicGlyph Action { get; set; }
}
