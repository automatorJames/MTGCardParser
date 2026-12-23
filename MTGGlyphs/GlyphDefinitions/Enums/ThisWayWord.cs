namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What came of an effect, before "this way": "you draw one or more cards", "you put no cards into your hand", "no life is lost".</summary>
public enum ThisWayWord
{
    [RegexPattern("you draw one or more cards")]
    YouDrew,
    [RegexPattern("you put no cards into your hand")]
    YouPutNothingIntoYourHand,
    [RegexPattern("you didn't draw cards")]
    YouDidntDraw,
    [RegexPattern("you didn't create a token")]
    YouDidntCreateToken,
    [RegexPattern("you lost life", "you lose life")]
    YouLostLife,
    [RegexPattern("no counters were removed")]
    NoCountersWereRemoved,
    [RegexPattern("no life is lost")]
    NoLifeWasLost
}
