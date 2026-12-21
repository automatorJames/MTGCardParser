namespace MTGGlyphs.GlyphDefinitions;

/// <summary>How often a permission may be used, before it: "once each turn," (any turn) or "once during each of your turns," (yours only).</summary>
public enum OncePerTurnWindow
{
    [RegexPattern("once each turn,")]
    EachTurn,

    [RegexPattern("once during each of your turns,")]
    EachOfYourTurns
}
