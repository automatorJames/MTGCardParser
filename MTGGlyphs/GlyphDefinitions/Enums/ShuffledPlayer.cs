namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Whom a spell or ability makes shuffle: "a player", "its controller".</summary>
/// <exampledoc>Widespread Panic</exampledoc>
/// <examplecapture>its controller</examplecapture>
public enum ShuffledPlayer
{
    [RegexPattern("a player")]
    AnyPlayer,
    [RegexPattern("its controller")]
    ItsController
}
