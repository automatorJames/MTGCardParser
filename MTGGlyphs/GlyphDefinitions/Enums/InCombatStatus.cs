namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A creature's part in combat: "attacking", "attacking alone", "blocking", "attacking or blocking", in "that's attacking or blocking", "each creature it's blocking".</summary>
public enum InCombatStatus
{
    [RegexPattern("attacking or blocking")]
    AttackingOrBlocking,

    [RegexPattern("attacking alone")]
    AttackingAlone,

    Attacking,

    Blocking
}
