namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What a player did in the effect just described, after "who" and before "this way": "discarded" ("didn't discard"), "sacrificed", "exiled", "revealed", "milled".</summary>
public enum DeedThisWay
{
    [RegexPattern("discarded", "discard")]
    Discarded,

    [RegexPattern("sacrificed", "sacrifice")]
    Sacrificed,

    [RegexPattern("exiled", "exile")]
    Exiled,

    [RegexPattern("revealed", "reveal")]
    Revealed,

    [RegexPattern("milled", "mill")]
    Milled
}
