namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What a player attacks, between "attack" and "with" in a trigger condition: "you attack a player with one or more equipped creatures", "you attack a player or planeswalker with …".</summary>
public enum AttackedDefender
{
    [RegexPattern("a player or planeswalker")]
    PlayerOrPlaneswalker,

    [RegexPattern("a player")]
    Player,

    // "A player attacks enchanted player with one or more creatures": the player the curse is on.
    [RegexPattern("enchanted player")]
    EnchantedPlayer
}
