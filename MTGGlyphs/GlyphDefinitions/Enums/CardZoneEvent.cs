namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A card changing zones, as a trigger's event: "leave your graveyard", "is put into your graveyard from your library", "are put into a graveyard from anywhere", "is put into exile from your graveyard", "leaves an opponent's graveyard".</summary>
public enum CardZoneEvent
{
    [RegexPattern("leaves your graveyard", "leave your graveyard")]
    LeaveYourGraveyard,

    [RegexPattern("leaves an opponent's graveyard", "leave an opponent's graveyard")]
    LeaveAnOpponentsGraveyard,

    [RegexPattern("(is|are) put into your graveyard from anywhere")]
    PutIntoYourGraveyardFromAnywhere,

    [RegexPattern("(is|are) put into an opponent's graveyard from anywhere")]
    PutIntoAnOpponentsGraveyardFromAnywhere,

    [RegexPattern("(is|are) put into (a graveyard|graveyards) from anywhere")]
    PutIntoAGraveyardFromAnywhere,

    [RegexPattern("(is|are) put into your graveyard from your library")]
    PutIntoYourGraveyardFromYourLibrary,

    // "Whenever one or more nonland cards are milled": put into a graveyard from a library, anyone's.
    [RegexPattern("(is|are) milled", "(is|are) put into a graveyard from a library")]
    PutIntoAGraveyardFromALibrary,
    [RegexPattern("(is|are) put into an opponent's graveyard from their library")]
    PutIntoAnOpponentsGraveyardFromTheirLibrary,

    [RegexPattern("(is|are) put into your hand from your graveyard")]
    PutIntoYourHandFromYourGraveyard,

    [RegexPattern("(is|are) put into exile from your graveyard")]
    ExiledFromYourGraveyard,

    [RegexPattern("(is|are) put into exile from graveyards and/or the battlefield")]
    ExiledFromGraveyardsOrTheBattlefield,

    [RegexPattern("(is|are) put into a library from anywhere")]
    PutIntoALibrary,

    [RegexPattern("(is|are) put into your graveyard from your hand or library")]
    PutIntoYourGraveyardFromHandOrLibrary,
    [RegexPattern("(is|are) put into exile from your library and/or your graveyard")]
    ExiledFromYourLibraryOrGraveyard,
    [RegexPattern("(is|are) put into exile(?: from anywhere)?")]
    PutIntoExile
}
