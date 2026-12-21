namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The verb of a spell-cast trigger, with the magecraft widening: "whenever you cast a spell", "whenever a player casts a red spell", "whenever you cast or copy an instant or sorcery spell", "whenever you copy a spell".</summary>
public enum CastVerb
{
    [RegexPattern("cast or copy", "casts or copies")]
    CastOrCopy,

    /// <summary>"Whenever you copy a spell", "whenever you copy an instant spell": the copy only.</summary>
    [RegexPattern("copy", "copies")]
    Copy,

    [RegexPattern("casts?")]
    Cast
}
