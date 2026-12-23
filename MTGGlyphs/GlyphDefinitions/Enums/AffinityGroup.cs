namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What affinity counts where that is no single kind of permanent: "affinity for artifact creatures", "affinity for snow lands", "affinity for historic permanents".</summary>
public enum AffinityGroup
{
    [RegexPattern("artifact creatures")]
    ArtifactCreatures,

    [RegexPattern("snow lands")]
    SnowLands,

    [RegexPattern("historic permanents")]
    HistoricPermanents
}
