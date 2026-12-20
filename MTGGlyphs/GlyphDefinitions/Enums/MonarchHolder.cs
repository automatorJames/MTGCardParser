namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Who is (or isn't) the monarch, in "you're the monarch", "an opponent is the monarch", "there is no monarch".</summary>
public enum MonarchHolder
{
    [RegexPattern("you're the", "you are the")]
    You,

    [RegexPattern("you're not the", "you aren't the", "you are not the")]
    NotYou,

    [RegexPattern("an opponent is the")]
    AnOpponent,

    [RegexPattern("defending player is the")]
    DefendingPlayer,

    [RegexPattern("that player is the")]
    ThatPlayer,

    [RegexPattern("there is no")]
    NoOne
}
