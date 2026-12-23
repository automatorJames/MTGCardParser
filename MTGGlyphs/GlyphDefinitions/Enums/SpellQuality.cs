namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What a spell is or how it was cast, said after its noun: "whenever you cast an instant or sorcery spell with a single target", "whenever you cast a spell that's exactly two colors", "whenever you cast a spell using teamwork".</summary>
public enum SpellQuality
{
    [RegexPattern("with a single target")]
    WithASingleTarget,

    [RegexPattern("with one or more targets")]
    WithTargets,

    [RegexPattern("that's exactly two colors")]
    ExactlyTwoColors,

    [RegexPattern("that's one or more colors")]
    OneOrMoreColors,

    [RegexPattern("using teamwork")]
    UsingTeamwork
}
