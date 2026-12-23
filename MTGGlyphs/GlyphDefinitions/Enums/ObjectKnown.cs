namespace MTGGlyphs.GlyphDefinitions;

/// <summary>An object an earlier line chose or exiled, whose abilities are had: "the chosen permanent", "the last chosen card", "the exiled card", "the exiled cards used to craft it".</summary>
public enum ObjectKnown
{
    [RegexPattern("the chosen permanent")]
    ChosenPermanent,

    [RegexPattern("the last chosen card")]
    LastChosenCard,

    [RegexPattern("the exiled card")]
    ExiledCard,

    [RegexPattern("the exiled cards used to craft it")]
    CardsUsedToCraftIt
}
