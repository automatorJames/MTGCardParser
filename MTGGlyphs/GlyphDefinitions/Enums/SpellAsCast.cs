namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The permanent as the spell it was, by its pronoun: "cast it", "cast them", "cast him".</summary>
public enum SpellAsCast
{
    [RegexPattern("cast it")]
    It,
    [RegexPattern("cast them")]
    Them,
    [RegexPattern("cast him")]
    Him,
    [RegexPattern("cast her")]
    Her
}
