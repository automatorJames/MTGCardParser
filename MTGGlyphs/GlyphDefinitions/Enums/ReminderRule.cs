namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A stock reminder sentence with nothing variable but which rule it is: "zero is even", "piles can be empty", "round up each time", "they're affected by summoning sickness", "you can't look at it", "do this before you draw", "this effect doesn't end", "that spell won't resolve".</summary>
public enum ReminderRule
{
    [RegexPattern("zero is even")]
    ZeroIsEven,

    [RegexPattern("they're (?:still )?affected by summoning sickness")]
    AffectedBySummoningSickness,

    [RegexPattern("you can't look at it")]
    CantLookAtIt,

    [RegexPattern("do this before you draw")]
    DoThisBeforeYouDraw,

    [RegexPattern("piles can be empty")]
    PilesCanBeEmpty,

    [RegexPattern("round up each time")]
    RoundUpEachTime,

    [RegexPattern("round down each time")]
    RoundDownEachTime,

    [RegexPattern("it's every creature type")]
    EveryCreatureType,

    [RegexPattern("this effect doesn't end")]
    EffectDoesntEnd,

    [RegexPattern("the spell has no effect")]
    SpellHasNoEffect,

    [RegexPattern("that spell won't resolve")]
    SpellWontResolve,

    [RegexPattern("it can attack this turn")]
    CanAttackThisTurn,

    [RegexPattern("count each ability only once")]
    CountEachAbilityOnce,

    // Living metal's reminder.
    [RegexPattern("during your turn, this vehicle is also a creature")]
    VehicleIsCreatureDuringYourTurn,

    // Goad's reminder, for one creature or several.
    [RegexPattern("(?:until your next turn, )?(?:that creature attacks|it attacks|those creatures attack|they attack|the goaded creatures attack) each combat if able and attacks? a player other than you if able")]
    GoadRule,

    // Time travel's reminder ("then do it two more times" after "time travel three times").
    [RegexPattern("for each suspended card you own and each permanent you control with a time counter on it, you may add or remove a time counter")]
    TimeTravelRule,

    [RegexPattern("then do it (?:one|two) more times?")]
    DoItMoreTimes,

    // Melee's, dethrone's, assist's and myriad's reminders (the keywords are the engine's).
    [RegexPattern(@"whenever this creature attacks, it gets \+1/\+1 until end of turn for each opponent you attacked this combat")]
    MeleeRule,

    [RegexPattern(@"whenever this creature attacks the player with the most life or tied for most life, put a \+1/\+1 counter on it")]
    DethroneRule,

    [RegexPattern(@"another player can pay up to \{(?:\d+|x)\} of this spell's cost")]
    AssistRule,

    [RegexPattern("whenever this creature attacks, for each opponent other than defending player, you may create a token copy that's tapped and attacking that player or a planeswalker they control")]
    MyriadRule,

    [RegexPattern("exile the tokens at end of combat")]
    MyriadTokensExiled,

    // Craft's, whatever it is crafted with.
    [RegexPattern(@"(?:\{[^}]+\})+, exile this artifact, exile [^:]+: return this card transformed under its owner's control")]
    CraftRule,

    // More than meets the eye's reminder.
    [RegexPattern(@"you may cast this card converted for (?:\{[^}]+\})+")]
    CastConvertedForCost
}
