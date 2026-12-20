namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Counters of two kinds put on one permanent: "put two +1/+1 counters and a flying counter on target attacking creature", "put two +1/+1 counters and a trample counter on that creature".</summary>
/// <exampledoc>Guide of Souls</exampledoc>
/// <examplecapture>put two +1/+1 counters and a flying counter on target attacking creature</examplecapture>
public class PlaceTwoKindsOfCounters : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => [Prop(Action), Prop(First), "and", Prop(Second), Prop(Place)];

    public CounterAction Action { get; set; }
    public Counters First { get; set; }
    public Counters Second { get; set; }
    public CounterPlace Place { get; set; }
}
