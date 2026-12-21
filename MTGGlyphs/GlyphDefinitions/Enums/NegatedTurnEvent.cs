namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Something that happened to nobody this turn, as a condition's event: "no creatures died", "no permanents left the battlefield", "no creatures attacked".</summary>
public enum NegatedTurnEvent
{
    [RegexPattern("no creatures died")]
    NoCreaturesDied,

    [RegexPattern("no permanents left the battlefield")]
    NoPermanentsLeft,

    [RegexPattern("no creatures attacked")]
    NoCreaturesAttacked
}
