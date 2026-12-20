namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Something that happened to nobody this turn, as a condition's event: "no creatures died", "no permanents left the battlefield".</summary>
public enum NegatedTurnEvent
{
    [RegexPattern("no creatures died")]
    NoCreaturesDied,

    [RegexPattern("no permanents left the battlefield")]
    NoPermanentsLeft
}
