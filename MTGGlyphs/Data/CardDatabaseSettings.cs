namespace MTGGlyphs.Data;

/// <summary>
/// Where the card database is: the <c>CardDatabase</c> section of <c>MTGGlyphs.settings.json</c> (overlaid with
/// <c>MTGGlyphs.settings.{environment}.json</c>), which the build copies beside whatever app references this project.
/// </summary>
public class CardDatabaseSettings
{
    public string ConnectionString { get; init; }

    public static CardDatabaseSettings Current { get; } =
        GlobalSettings.ReadSection<CardDatabaseSettings>("CardDatabase", "MTGGlyphs.settings")
            ?? throw new InvalidOperationException($"No 'CardDatabase' section was found in MTGGlyphs.settings.json under {AppContext.BaseDirectory}.");
}
