namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What can't happen to a permanent, beside what it can't do in combat.</summary>
public enum CantHappen
{
    [RegexPattern("transform")]
    Transform,

    [RegexPattern("phase in")]
    PhaseIn,

    [RegexPattern("be turned face up")]
    BeTurnedFaceUp
}
