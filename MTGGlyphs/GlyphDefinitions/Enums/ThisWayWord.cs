namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What came of an effect, before "this way": "you draw one or more cards", "you put no cards into your hand", "no life is lost".</summary>
public enum ThisWayWord
{
    [RegexPattern("you draw one or more cards")]
    YouDrew,
    [RegexPattern("you put no cards into your hand")]
    YouPutNothingIntoYourHand,
    [RegexPattern("no life is lost")]
    NoLifeWasLost
}
