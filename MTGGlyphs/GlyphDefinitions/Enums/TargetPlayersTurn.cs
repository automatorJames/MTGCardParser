namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Whose turn is waited for, where the player is a target: "target player's", "target opponent's".</summary>
public enum TargetPlayersTurn
{
    [RegexPattern("target player's")]
    Player,

    [RegexPattern("target opponent's")]
    Opponent
}
