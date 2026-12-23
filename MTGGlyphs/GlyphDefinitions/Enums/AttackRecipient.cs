namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Whom a creature attacks, after "attack" or "attacking": "can't attack you", "can't attack you or planeswalkers you control", "that's attacking you", "attack a player".</summary>
public enum AttackRecipient
{
    [RegexPattern("you or planeswalkers you control")]
    YouOrYourPlaneswalkers,

    You,

    [RegexPattern("one of your opponents")]
    AnOpponent,

    [RegexPattern("a player")]
    APlayer,

    // "Xantcha attacks each combat if able and can't attack its owner or planeswalkers its owner controls".
    [RegexPattern("its owner or planeswalkers its owner controls")]
    ItsOwnerOrTheirPlaneswalkers,

    // "Alexios … can't attack its owner".
    [RegexPattern("its owner")]
    ItsOwner
}
