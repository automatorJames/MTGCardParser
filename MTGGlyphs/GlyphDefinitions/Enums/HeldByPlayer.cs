namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What a player is said to have a number of: "(with four or more) cards in hand", "poison counters".</summary>
public enum HeldByPlayer
{
    [RegexPattern(@"cards in hand")]
    CardsInHand,

    [RegexPattern(@"poison counters")]
    PoisonCounters
}
