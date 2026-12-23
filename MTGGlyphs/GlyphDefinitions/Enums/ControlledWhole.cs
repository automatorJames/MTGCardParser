namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What a player controls all of: "a permanent of each color", "each creature on the battlefield with the greatest power".</summary>
public enum ControlledWhole
{
    [RegexPattern("a permanent of each color")]
    PermanentOfEachColor,
    [RegexPattern("each creature on the battlefield with the greatest power")]
    EachCreatureWithGreatestPower
}
