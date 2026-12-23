namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Something happening to a permanent that a "when" or "whenever" trigger watches for: "enters" ("enters the battlefield"), "dies", "leaves the battlefield", "attacks", "blocks", "becomes tapped", "is dealt damage", "deals combat damage to a player", "is tapped for mana", "mutates", "crews a vehicle", "is put into a graveyard from the battlefield".</summary>
public enum PermanentEvent
{
    [RegexPattern("dies", "die")]
    Dies,

    [RegexPattern("enters transformed")]
    EntersTransformed,

    [RegexPattern("enters attacking")]
    EntersAttacking,

    [RegexPattern("enters untapped")]
    EntersUntapped,

    [RegexPattern("enters from your graveyard")]
    EntersFromYourGraveyard,

    [RegexPattern("enters from your hand")]
    EntersFromYourHand,

    [RegexPattern("enters from exile")]
    EntersFromExile,

    [RegexPattern("enters from anywhere other than your hand")]
    EntersFromAnywhereButHand,

    [RegexPattern("enters from a graveyard")]
    EntersFromAGraveyard,

    [RegexPattern("enters the battlefield", "enter the battlefield", "enters", "enter")]
    EntersTheBattlefield,

    [RegexPattern("leaves the battlefield without dying", "leave the battlefield without dying")]
    LeavesTheBattlefieldWithoutDying,

    [RegexPattern("leaves the battlefield", "leave the battlefield")]
    LeavesTheBattlefield,

    [RegexPattern("is put into a graveyard from the battlefield", "are put into a graveyard from the battlefield")]
    IsPutIntoAGraveyardFromTheBattlefield,

    IsPutIntoAGraveyardFromAnywhere,

    IsPutIntoAGraveyard,

    // "Whenever a creature is exiled from the battlefield" (the older "is put into exile from the battlefield").
    [RegexPattern("is put into exile from the battlefield", "are put into exile from the battlefield", "is exiled from the battlefield", "are exiled from the battlefield", "is put into exile", "are put into exile")]
    IsPutIntoExileFromTheBattlefield,

    [RegexPattern("is returned to your hand from the battlefield")]
    IsReturnedToYourHandFromTheBattlefield,

    [RegexPattern("is returned to your hand")]
    IsReturnedToYourHand,

    [RegexPattern("is returned to a player's hand")]
    IsReturnedToAPlayersHand,

    [RegexPattern("is returned to its owner's hand", "are returned to hand")]
    IsReturnedToHand,

    IsTurnedFaceUp,

    BlocksOrBecomesBlocked,

    [RegexPattern("attacks and isn't blocked")]
    AttacksAndIsntBlocked,

    AttacksOrBlocks,

    [RegexPattern("attacks you or a planeswalker you control")]
    AttacksYouOrAPlaneswalkerYouControl,

    [RegexPattern("attacks you", "attack you")]
    AttacksYou,

    // "Whenever a creature attacks one of your opponents or a planeswalker they control".
    [RegexPattern("attacks? one of your opponents or a planeswalker (?:they control|an opponent controls)")]
    AttacksAnOpponentOrTheirPlaneswalker,

    // "Whenever a creature attacks one of your opponents".
    [RegexPattern("attacks one of your opponents", "attack one of your opponents", "attacks an opponent", "attack an opponent")]
    AttacksAnOpponent,

    [RegexPattern("attacks a player alone")]
    AttacksAPlayerAlone,

    [RegexPattern("attacks a player", "attack a player", "attack one or more players")]
    AttacksAPlayer,

    [RegexPattern("attacks a battle", "attack a battle")]
    AttacksABattle,

    [RegexPattern("attacks alone", "attack alone")]
    AttacksAlone,

    [RegexPattern("attacks", "attack")]
    Attacks,

    [RegexPattern("blocks two or more creatures")]
    BlocksTwoOrMoreCreatures,

    [RegexPattern("blocks a creature")]
    BlocksACreature,

    [RegexPattern("blocks", "block")]
    Blocks,

    // "Whenever one or more creatures you control become blocked".
    [RegexPattern("becomes blocked", "become blocked")]
    BecomesBlocked,

    [RegexPattern("becomes crewed")]
    BecomesCrewed,

    [RegexPattern("becomes saddled")]
    BecomesSaddled,

    [RegexPattern("mentors a creature")]
    Mentors,

    [RegexPattern("transforms", "transform")]
    Transforms,

    [RegexPattern("is sacrificed", "sacrificed")]
    Sacrificed,

    [RegexPattern("is destroyed", "destroyed")]
    Destroyed,

    [RegexPattern("fights", "fight")]
    Fights,

    [RegexPattern("becomes tapped", "become tapped")]
    BecomesTapped,

    BecomesUntapped,

    BecomesMonstrous,

    [RegexPattern("becomes renowned")]
    BecomesRenowned,

    [RegexPattern("mutates")]
    Mutates,

    [RegexPattern("evolves")]
    Evolves,

    [RegexPattern("trains")]
    Trains,

    [RegexPattern("exploits a creature")]
    ExploitsACreature,

    [RegexPattern("enlists a creature")]
    EnlistsACreature,

    [RegexPattern("crews a vehicle")]
    CrewsAVehicle,

    [RegexPattern("is tapped for mana")]
    IsTappedForMana,

    [RegexPattern("is dealt excess noncombat damage", "are dealt excess noncombat damage")]
    IsDealtExcessNoncombatDamage,

    [RegexPattern("is dealt excess damage", "are dealt excess damage")]
    IsDealtExcessDamage,

    IsDealtCombatDamage,

    // "Whenever Smaug is dealt noncombat damage".
    IsDealtNoncombatDamage,

    IsDealtDamage,

    [RegexPattern("deals combat damage to a player or planeswalker", "deal combat damage to a player or planeswalker")]
    DealsCombatDamageToAPlayerOrPlaneswalker,

    [RegexPattern("deals combat damage to a player or battle", "deal combat damage to a player or battle")]
    DealsCombatDamageToAPlayerOrBattle,

    [RegexPattern("deals combat damage to a player", "deal combat damage to a player", "deals combat damage to one or more players", "deal combat damage to one or more players")]
    DealsCombatDamageToAPlayer,

    [RegexPattern("deals combat damage to an opponent", "deal combat damage to an opponent")]
    DealsCombatDamageToAnOpponent,

    [RegexPattern("deals combat damage to one of your opponents", "deal combat damage to one of your opponents")]
    DealsCombatDamageToOneOfYourOpponents,

    [RegexPattern("deals combat damage to you", "deal combat damage to you")]
    DealsCombatDamageToYou,

    [RegexPattern("deals combat damage to enchanted player")]
    DealsCombatDamageToEnchantedPlayer,

    // "Whenever this creature attacks the player with the most life or tied for most life" (as dethrone's reminder says).
    [RegexPattern("attacks the player with the most life or tied for most life")]
    AttacksThePlayerWithTheMostLife,

    // "Whenever equipped creature attacks the monarch".
    [RegexPattern("attacks the monarch")]
    AttacksTheMonarch,

    // "Whenever a creature attacks enchanted player": the player the curse is on.
    [RegexPattern("attacks enchanted player", "attack enchanted player")]
    AttacksEnchantedPlayer,

    [RegexPattern("deals combat damage to a creature")]
    DealsCombatDamageToACreature,

    [RegexPattern("deals combat damage to one or more blocking creatures")]
    DealsCombatDamageToOneOrMoreBlockingCreatures,

    [RegexPattern("deals combat damage", "deal combat damage")]
    DealsCombatDamage,

    // ("One or more of your opponents": with two players, the one there is.)
    [RegexPattern("deals noncombat damage to an opponent", "deals noncombat damage to one or more of your opponents")]
    DealsNoncombatDamageToAnOpponent,

    [RegexPattern("deals damage to one or more permanents and/or players")]
    DealsDamageToOneOrMore,

    [RegexPattern("deals damage to a creature or opponent")]
    DealsDamageToACreatureOrOpponent,

    [RegexPattern("deals damage to a player or planeswalker", "deal damage to a player or planeswalker")]
    DealsDamageToAPlayerOrPlaneswalker,

    [RegexPattern("deals damage to a player", "deal damage to a player")]
    DealsDamageToAPlayer,

    [RegexPattern("deals damage to an opponent or battle", "deal damage to an opponent or battle")]
    DealsDamageToAnOpponentOrBattle,

    [RegexPattern("deals damage to an opponent", "deal damage to an opponent")]
    DealsDamageToAnOpponent,

    [RegexPattern("deals damage to you")]
    DealsDamageToYou,

    [RegexPattern("deals damage to a creature")]
    DealsDamageToACreature,

    [RegexPattern("deals damage to one or more creatures")]
    DealsDamageToOneOrMoreCreatures,

    [RegexPattern("deals damage", "deal damage")]
    DealsDamage
}
