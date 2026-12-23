namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A counter of the kind chosen or named just before: "put an additional counter of that kind on that permanent", "put a counter of that kind on it".</summary>
/// <exampledoc>Ichormoon Gauntlet</exampledoc>
/// <examplecapture>put an additional counter of that kind on that permanent</examplecapture>
public class CounterOfThatKind : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => ["put", Alt("an additional counter", "another counter", "a counter"), "of that kind on", Prop(On)];

    public CounterRecipient On { get; set; }
}
