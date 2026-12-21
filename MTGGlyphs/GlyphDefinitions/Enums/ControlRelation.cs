namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The relation between a player and what's theirs, in a controller phrase: "you control", "target player owns", "you own or control", "both own and control", "an opponent controls".</summary>
public enum ControlRelation
{
    [RegexPattern("owns? or controls?")]
    OwnOrControl,

    [RegexPattern("both own and control")]
    BothOwnAndControl,

    /// <summary>"Creatures you control but don't own".</summary>
    [RegexPattern("controls? but (?:don't|doesn't) own")]
    ControlButDontOwn,

    /// <summary>"A creature you own but don't control".</summary>
    [RegexPattern("owns? but (?:don't|doesn't) control")]
    OwnButDontControl,

    [RegexPattern("controls?")]
    Control,

    [RegexPattern("owns?")]
    Own
}
