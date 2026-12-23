namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Things that happened, counted: "flip you won", "time it regenerated this turn", "+1/+1 counter you put on a creature this way".</summary>
public enum CountedEvents
{
    [RegexPattern(@"flips? you won")]
    Won,

    [RegexPattern(@"\{e\} paid this way")]
    EnergyPaid,

    [RegexPattern(@"[+-]1/[+-]1 counters? you put on a creature this way")]
    CountersPut,

    [RegexPattern(@"cards? they revealed this way")]
    RevealedByThem,

    [RegexPattern(@"cards? you put on top of your library")]
    PutOnLibrary,

    [RegexPattern(@"creatures? devoured this way")]
    Devoured,

    [RegexPattern(@"times? it regenerated this turn")]
    Regenerated,

    [RegexPattern(@"times? it has attacked this turn")]
    Attacked,

    [RegexPattern(@"times? you descended this turn")]
    Descended,

    [RegexPattern(@"spells? you've cast (?:this turn from anywhere other than your hand|from anywhere other than your hand this turn)")]
    CastFromElsewhere,

    [RegexPattern(@"spells? you've cast this turn other than the first")]
    CastAfterTheFirst
}
