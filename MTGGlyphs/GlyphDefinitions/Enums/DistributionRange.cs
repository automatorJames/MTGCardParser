namespace MTGGlyphs.GlyphDefinitions;

/// <summary>How many objects counters are distributed among: "one or two", "one, two, or three", "any number of", "up to two", in "distribute two +1/+1 counters among one or two target creatures".</summary>
public enum DistributionRange
{
    [RegexPattern("one or two")]
    OneOrTwo,

    [RegexPattern("one, two, or three")]
    OneTwoOrThree,

    [RegexPattern("any number of")]
    AnyNumber,

    // "Distribute two +1/+1 counters among up to two target creatures": none at all is a choice too.
    [RegexPattern("up to two")]
    UpToTwo,

    [RegexPattern("up to three")]
    UpToThree,

    [RegexPattern("up to four")]
    UpToFour
}
