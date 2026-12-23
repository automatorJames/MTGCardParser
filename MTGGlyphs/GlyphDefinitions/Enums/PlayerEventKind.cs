namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Something a player does or has done to them that a "whenever" trigger watches for, singular or plural: "gain life", "lose life", "draw your second card each turn", "discard a card", "surveil", "commit a crime", "win a coin flip", "roll one or more dice", "play a land", "search your library", "is dealt damage" ("whenever you gain life, ...", "whenever an opponent is dealt combat damage, ...").</summary>
public enum PlayerEventKind
{
    [RegexPattern("gains? life")]
    GainsLife,

    [RegexPattern("loses? life")]
    LosesLife,

    [RegexPattern("gains? or loses? life")]
    GainsOrLosesLife,

    [RegexPattern("pays? life")]
    PaysLife,

    [RegexPattern("draws? (your|their) first card each turn")]
    DrawsFirstCardEachTurn,

    [RegexPattern("rolls? a natural 20")]
    RollsANatural20,

    [RegexPattern("solves? a case")]
    SolvesACase,

    [RegexPattern("draws? (your|their) first card during each of (your|their) draw steps")]
    DrawsFirstCardInDrawStep,
    [RegexPattern("rolls? a die's highest natural result")]
    RollsTheHighestNaturalResult,
    [RegexPattern("gains? control of a permanent from you")]
    GainsControlOfAPermanentFromYou,
    [RegexPattern("draws? (your|their) second card each turn")]
    DrawsSecondCardEachTurn,

    [RegexPattern("draws their second card during their turn")]
    DrawsSecondCardDuringTheirTurn,

    [RegexPattern("casts their second spell during their turn")]
    CastsSecondSpellDuringTheirTurn,

    // "When you draw your third card in a turn, return this card from your graveyard to the battlefield tapped."
    [RegexPattern("draws? (your|their) third card (each|in a) turn")]
    DrawsThirdCardEachTurn,

    [RegexPattern("cycles? or discards? (a|another) card")]
    CyclesOrDiscardsACard,

    [RegexPattern("discards? a card")]
    DiscardsACard,

    [RegexPattern("discards? one or more cards")]
    DiscardsOneOrMoreCards,

    [RegexPattern("cycles? a card")]
    CyclesACard,

    [RegexPattern("cycles? another card")]
    CyclesAnotherCard,

    [RegexPattern("cycles? this card")]
    CyclesThisCard,

    [RegexPattern("sacrifices? another permanent")]
    SacrificesAnotherPermanent,

    [RegexPattern("scry or surveil", "scries or surveils")]
    ScriesOrSurveils,

    [RegexPattern("surveils?")]
    Surveils,

    [RegexPattern("scry|scries")]
    Scries,

    [RegexPattern("commits? a crime")]
    CommitsACrime,

    // "Whenever enchanted player is attacked": one or more creatures attack that player.
    [RegexPattern("is attacked", "are attacked")]
    IsAttacked,

    // "Whenever a player attacks one of your opponents": one or more creatures attack an opponent of yours.
    [RegexPattern("attacks? one (?:or more )?of your opponents")]
    AttacksOneOfYourOpponents,

    // "Whenever you attack a player": one or more of the creatures attack a player (not only planeswalkers or battles).
    [RegexPattern("attacks? a player")]
    AttacksAPlayer,

    // "Whenever an opponent attacks you": one or more of their creatures attack you (not only your planeswalkers or battles).
    [RegexPattern("attacks? you")]
    AttacksYou,

    [RegexPattern("attacks?")]
    Attacks,

    [RegexPattern("wins? a coin flip")]
    WinsACoinFlip,

    [RegexPattern("loses? a coin flip")]
    LosesACoinFlip,

    [RegexPattern("clash(?:es)? and wins?|wins? a clash")]
    ClashesAndWins,

    [RegexPattern("rolls? one or more dice")]
    RollsOneOrMoreDice,

    [RegexPattern(@"gets? one or more \{e\}(?: \(energy counters\))?")]
    GetsEnergy,

    [RegexPattern("activates? an exhaust ability")]
    ActivatesExhaustAbility,

    [RegexPattern("activates? a boast ability")]
    ActivatesBoastAbility,

    [RegexPattern("plays? a land or casts? a spell")]
    PlaysALandOrCastsASpell,

    [RegexPattern("plays? a land")]
    PlaysALand,

    [RegexPattern("shuffles? (your|their) library")]
    ShufflesLibrary,

    [RegexPattern("search(?:es)? (your|their) library")]
    SearchesLibrary,

    [RegexPattern("kicks? a spell")]
    KicksASpell,

    [RegexPattern("investigates?")]
    Investigates,

    [RegexPattern("completes? a dungeon")]
    CompletesADungeon,

    [RegexPattern("gives? a gift")]
    GivesAGift,

    [RegexPattern("turns? a permanent face up")]
    TurnsAPermanentFaceUp,

    [RegexPattern("manifests? dread")]
    ManifestsDread,

    [RegexPattern("fully unlocks? a room")]
    FullyUnlocksARoom,

    [RegexPattern("(?:is|are) dealt noncombat damage")]
    IsDealtNoncombatDamage,

    [RegexPattern("(?:is|are) dealt combat damage")]
    IsDealtCombatDamage,

    [RegexPattern("(?:is|are) dealt damage")]
    IsDealtDamage
}
