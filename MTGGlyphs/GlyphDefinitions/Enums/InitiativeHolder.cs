namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Who has (or doesn't have) the initiative, in "you have the initiative", "an opponent has the initiative", "you or a player you're attacking has the initiative".</summary>
public enum InitiativeHolder
{
    [RegexPattern("you have")]
    You,

    [RegexPattern("you don't have", "you do not have")]
    NotYou,

    [RegexPattern("an opponent has")]
    AnOpponent,

    [RegexPattern("defending player has")]
    DefendingPlayer,

    [RegexPattern("you or a player you're attacking has", "you or a player you are attacking has")]
    YouOrDefendingPlayer,

    [RegexPattern("no one has", "no player has")]
    NoOne
}
