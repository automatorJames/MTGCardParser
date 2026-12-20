namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A player losing every counter of a kind they have: "loses all rad counters", "you lose all experience counters".</summary>
/// <exampledoc>Survivor's Med Kit</exampledoc>
/// <examplecapture>loses all rad counters</examplecapture>
public class LosesAllCountersOfKind : Glyph, IPredicate, IConjoinedPredicate
{
    public override Nib[] Nibs => [Pattern("loses?"), "all", Prop(Kind), "counters"];

    public CounterType Kind { get; set; }
}
