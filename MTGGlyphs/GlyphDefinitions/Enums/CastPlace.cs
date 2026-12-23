namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Where this spell is cast from: "from your hand", "from anywhere other than exile".</summary>
/// <exampledoc>Banish into Fable</exampledoc>
/// <examplecapture>from your hand</examplecapture>
public enum CastPlace
{
    [RegexPattern("from your hand")]
    YourHand,
    [RegexPattern("from anywhere other than exile")]
    ButExile,
    [RegexPattern("from exile")]
    Exile
}
