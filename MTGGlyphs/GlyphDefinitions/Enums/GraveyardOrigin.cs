namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Where a card going to a graveyard comes from: "from the battlefield" or "from anywhere", in "is put into your graveyard from the battlefield", "be put into a graveyard from anywhere".</summary>
public enum GraveyardOrigin
{
    FromTheBattlefield,
    [RegexPattern("from anywhere other than the battlefield")]
    FromAnywhereOtherThanTheBattlefield,

    FromAnywhere
}
