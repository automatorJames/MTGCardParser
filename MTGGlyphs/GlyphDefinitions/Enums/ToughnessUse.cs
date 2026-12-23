namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What a creature may be tapped for with its toughness counting: "crews vehicles", "saddles mounts and crews vehicles", "stations permanents", in "… using its toughness rather than its power".</summary>
public enum ToughnessUse
{
    [RegexPattern("saddles mounts and crews vehicles")]
    SaddlesAndCrews,

    [RegexPattern("crews vehicles")]
    Crews,

    [RegexPattern("stations permanents")]
    Stations
}
