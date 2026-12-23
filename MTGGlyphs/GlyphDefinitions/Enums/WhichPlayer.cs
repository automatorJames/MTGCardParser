namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A player or set of players named in rules text: "you", "each opponent", "each player", "an opponent", "any player", "no player", "defending player", "attacking player", "enchanted player"; the subject of player predicates and the player in conditions, triggers and comparisons.</summary>
public enum WhichPlayer
{
    [RegexPattern("your opponents")]
    YourOpponents,

    // "Your team" (Two-Headed Giant's wording: "creatures your team controls") is you in a two-player game.
    [RegexPattern("your team", "you")]
    You,

    [RegexPattern("each opponent", "each of your opponents")]
    EachOpponent,

    [RegexPattern("each of that player's opponents")]
    EachOfThatPlayersOpponents,

    // "It deals that much damage to each other opponent" than the one it dealt damage to: in a two-player game there is none.
    [RegexPattern("each other opponent")]
    EachOtherOpponent,

    [RegexPattern("the active player")]
    ActivePlayer,

    // "For each player, choose friend or foe. Each friend …. Each foe …" (FriendsAndFoes).
    [RegexPattern("each friend")]
    EachFriend,

    [RegexPattern("each foe")]
    EachFoe,

    [RegexPattern("each other player")]
    EachOtherPlayer,

    [RegexPattern("each player", "starting with you, each player(?! may pay any amount of mana)")]
    EachPlayer,

    [RegexPattern("an opponent of your choice")]
    OpponentOfYourChoice,

    [RegexPattern("an opponent", "any opponent", "another player", "one of your opponents")]
    AnyOpponent,

    [RegexPattern("no opponent")]
    NoOpponent,

    [RegexPattern("no player", "no one")]
    NoPlayer,

    [RegexPattern("a player", "any player")]
    AnyPlayer,

    [RegexPattern("players")]
    Players,

    [RegexPattern("defending player")]
    DefendingPlayer,

    [RegexPattern("attacking player", "the attacking player", "that attacking player")]
    AttackingPlayer,

    // "Enchanted opponent creates a clue token" (an aura with enchant opponent): the player it's on.
    [RegexPattern("enchanted player", "enchanted opponent")]
    EnchantedPlayer,

    // "The player to your right gains control of this artifact": in a two-player game, the opponent on either side.
    [RegexPattern("the player to your right", "the player to your left", "the opponent to your right", "the opponent to your left")]
    PlayerBesideYou
}
