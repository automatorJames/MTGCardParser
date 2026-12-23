namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Where the effect just described put something: "into your hand", "to your hand", "onto the battlefield", "into your graveyard".</summary>
public enum PutPlace
{
    [RegexPattern("into your hand")]
    PutIntoHand,

    [RegexPattern("to your hand")]
    Returned,

    [RegexPattern("onto the battlefield")]
    Enters,

    [RegexPattern("into your graveyard")]
    PutIntoAGraveyard
}
