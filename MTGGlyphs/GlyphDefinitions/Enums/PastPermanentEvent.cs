namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What a permanent did or had done to it earlier this turn, in the past tense: "entered the battlefield", "died", "attacked", "didn't attack", "blocked", "was blocked", "was dealt damage", "dealt combat damage to a player", "blocked or was blocked by" - in conditions ("a creature died this turn") and narrowing clauses ("that attacked this turn").</summary>
public enum PastPermanentEvent
{
    [RegexPattern("entered the battlefield", "entered")]
    Entered,

    [RegexPattern("didn't enter the battlefield", "didn't enter")]
    DidntEnter,

    [RegexPattern("fought")]
    Fought,
    [RegexPattern("died")]
    Died,

    [RegexPattern("left the battlefield")]
    LeftTheBattlefield,

    /// <summary>"Each creature you control that didn't attack or enter this turn": neither attacked nor entered.</summary>
    [RegexPattern("didn't attack or enter")]
    DidntAttackOrEnter,

    [RegexPattern("didn't attack")]
    DidntAttack,

    [RegexPattern("attacked")]
    Attacked,

    [RegexPattern("hasn't been exerted")]
    HasntBeenExerted,
    [RegexPattern("was dealt excess damage")]
    WasDealtExcessDamage,
    [RegexPattern("was dealt damage", "were dealt damage", "has been dealt damage", "have been dealt damage")]
    WasDealtDamage,

    [RegexPattern("wasn't dealt damage", "weren't dealt damage")]
    WasntDealtDamage,

    [RegexPattern("blocked or was blocked by", "blocked or were blocked by")]
    BlockedOrWasBlockedBy,

    [RegexPattern("was blocked by", "were blocked by")]
    WasBlockedBy,

    [RegexPattern("was blocked", "were blocked")]
    WasBlocked,

    [RegexPattern("blocked")]
    Blocked,

    [RegexPattern("was turned face up", "were turned face up")]
    WasTurnedFaceUp,

    [RegexPattern("regenerated")]
    Regenerated,

    [RegexPattern("dealt damage to an opponent")]
    DealtDamageToAnOpponent,

    [RegexPattern("dealt combat damage to a player")]
    DealtCombatDamageToAPlayer,

    [RegexPattern("didn't deal combat damage to a creature")]
    DidntDealCombatDamageToACreature,

    [RegexPattern("dealt damage to you")]
    DealtDamageToYou,

    // "Each creature that dealt damage to it this turn": with what it dealt it to after it.
    [RegexPattern("dealt damage to")]
    DealtDamageTo,

    [RegexPattern("dealt damage")]
    DealtDamage
}
