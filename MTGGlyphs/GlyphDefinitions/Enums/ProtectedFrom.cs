namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What something has protection from, where it is neither a kind nor a quality of one word: players, mana values, or what is found among other things.</summary>
public enum ProtectedFrom
{
    [RegexPattern("each of your opponents")]
    EachOfYourOpponents,

    [RegexPattern("the chosen player", "that player")]
    ThePlayer,

    [RegexPattern("the card type of your choice")]
    CardTypeOfYourChoice,

    [RegexPattern("the chosen card type")]
    TheChosenCardType,

    [RegexPattern("each of that (?:permanent|creature)'s colors")]
    EachOfItsColors,

    [RegexPattern(@"mana value \d+ or (?:greater|less)")]
    ManaValueBound,

    [RegexPattern("each (?:color|mana value) among (?:permanents|artifacts) you control")]
    EachAmongYours,

    [RegexPattern("each mana value of the chosen quality")]
    ManaValuesOfTheChosenQuality,

    [RegexPattern("each mana value other than the chosen number")]
    ManaValuesOtherThanChosen,

    [RegexPattern("spells that are one or more colors")]
    ColoredSpells,

    [RegexPattern("permanents that were cast this turn")]
    PermanentsCastThisTurn,

    [RegexPattern("(?:(?:instant|sorcery) )?spells")]
    Spells
}
