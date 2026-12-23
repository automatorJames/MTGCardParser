namespace MTGGlyphs.GlyphDefinitions;

/// <summary>An optional additional cost a spell was cast with, as the participle after "was": "kicked" ("this spell was kicked"), "bargained" ("this spell was bargained").</summary>
public enum OptionalCostVerb
{
    Kicked,
    Bargained,

    [RegexPattern("foretold")]
    Foretell
}
