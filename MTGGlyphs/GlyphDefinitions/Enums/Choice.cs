namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What "choose" picks when it isn't a targeted or described object: a player ("an opponent", "one of your opponents"), a characteristic ("a color", "a creature type", "a basic land type"), a name ("a nonland card name", "a card name other than a basic land card name"), a number ("a number between 1 and 10", "odd or even"), or "any target".</summary>
public enum Choice
{
    [RegexPattern("an opponent")]
    Opponent,

    [RegexPattern("a player")]
    Player,

    [RegexPattern("one of your opponents", "another player")]
    OneOfYourOpponents,

    [RegexPattern("a color")]
    Color,

    [RegexPattern("two colors")]
    TwoColors,

    [RegexPattern("a color word")]
    ColorWord,

    [RegexPattern("a basic land type")]
    BasicLandType,

    [RegexPattern("two basic land types")]
    TwoBasicLandTypes,

    [RegexPattern("a land type")]
    LandType,

    [RegexPattern("a nonbasic land type")]
    NonbasicLandType,

    [RegexPattern("a creature type")]
    CreatureType,

    [RegexPattern("a card type")]
    CardType,

    [RegexPattern("a permanent type")]
    PermanentType,

    [RegexPattern("(?:a|any) card name")]
    CardName,

    [RegexPattern("a nonland card name")]
    NonlandCardName,

    [RegexPattern("a noncreature, nonland card name")]
    NoncreatureNonlandCardName,

    [RegexPattern("a nonartifact, nonland card name")]
    NonartifactNonlandCardName,

    [RegexPattern("a card name other than a basic land card name")]
    NonbasicLandCardName,

    [RegexPattern("a number between [0-9]+ and [0-9]+")]
    NumberInRange,

    [RegexPattern("a number greater than 0")]
    PositiveNumber,

    [RegexPattern("a number")]
    Number,

    [RegexPattern("odd or even")]
    OddOrEven,

    [RegexPattern("any target")]
    AnyTarget
}
