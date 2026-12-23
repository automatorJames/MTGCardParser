namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Something done in a turn that one <see cref="TurnEvent"/> doesn't say: "you gained and lost life", "you've drawn more than one card".</summary>
public enum TurnDeed
{
    [RegexPattern("you gained and lost life")]
    GainedAndLostLife,
    [RegexPattern("you've activated a loyalty ability")]
    ActivatedLoyaltyAbility,
    [RegexPattern("you didn't activate a loyalty ability of a planeswalker")]
    ActivatedNoLoyaltyAbility,
    [RegexPattern("you've drawn more than one card")]
    DrewMoreThanOneCard,
    [RegexPattern("a card was put into exile", "one or more cards were put into exile")]
    CardPutIntoExile
}
