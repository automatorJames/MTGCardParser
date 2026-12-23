namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Players and permanents alike, as what becomes a target: "you and/or at least one permanent you control", "a player or permanent".</summary>
/// <exampledoc>Leyline of Combustion</exampledoc>
/// <examplecapture>you and/or at least one permanent you control</examplecapture>
public enum TargetedGroup
{
    [RegexPattern("you and/or at least one permanent you control")]
    YouOrYours,
    [RegexPattern("a player or permanent")]
    AnyOne
}
