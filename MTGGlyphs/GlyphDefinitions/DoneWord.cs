namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What the step before may have done, as what a "when … this way" asks: "you discard a card", "one or more cards are milled".</summary>
/// <exampledoc>Magma Pummeler</exampledoc>
/// <examplecapture>one or more counters are removed from this creature</examplecapture>
public enum DoneWord
{
    [RegexPattern("one or more counters are removed from this creature", "you remove a counter")]
    CountersRemoved,
    [RegexPattern("one or more cards are milled")]
    CardsMilled,
    [RegexPattern("it deals excess damage")]
    ExcessDamageDealt,
    [RegexPattern("you discard a card")]
    Discarded
}
