namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What a player did, or didn't do, earlier this turn: "cast", "didn't cast", "played", "gained life", "lost life", "searched their library", "sacrificed", "discarded", "was dealt combat damage", "attacked with" ("you didn't cast a spell this turn", "an opponent gained life this turn").</summary>
public enum PastPlayerAction
{
    [RegexPattern("didn't cast", "haven't cast", "hasn't cast")]
    DidntCast,

    [RegexPattern("cast", "has cast")]
    Cast,

    [RegexPattern("didn't play", "haven't played")]
    DidntPlay,

    [RegexPattern("played")]
    Played,

    [RegexPattern("gained life")]
    GainedLife,

    [RegexPattern("lost life")]
    LostLife,

    [RegexPattern("searched their library", "searched your library")]
    SearchedLibrary,

    [RegexPattern("sacrificed")]
    Sacrificed,

    [RegexPattern("discarded")]
    Discarded,

    [RegexPattern("was dealt damage", "were dealt damage", "has been dealt damage")]
    WasDealtDamage,

    [RegexPattern("was dealt combat damage", "were dealt combat damage", "has been dealt combat damage")]
    WasDealtCombatDamage,

    [RegexPattern("was dealt noncombat damage", "were dealt noncombat damage", "has been dealt noncombat damage")]
    WasDealtNoncombatDamage,

    [RegexPattern("attacked with")]
    AttackedWith,

    // "if a player attacked you during their last turn": declared attackers at you.
    [RegexPattern("attacked you")]
    AttackedYou,

    [RegexPattern("attacked")]
    Attacked
}
