namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What was done to a permanent or a spell to be rid of it.</summary>
public enum UndoingWord
{
    [RegexPattern("destroyed")]
    Destroyed,

    [RegexPattern("countered")]
    Countered,

    [RegexPattern("exiled")]
    Exiled
}
