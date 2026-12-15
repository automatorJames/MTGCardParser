namespace MTGDuel.Server;

/// <summary>Where the duel server finds its inputs and keeps its outputs (the "Duel" section of appsettings.json; any of them can be given on the command line, e.g. <c>--Duel:RulesPath=...</c>).</summary>
public sealed class DuelSettings
{
    /// <summary>The lowered corpus the engine plays from.</summary>
    public string RulesPath { get; set; } = "C:/Users/James/source/forge-study/lower-r15/rules.jsonl";

    /// <summary>The net decks: <c>&lt;format&gt;/&lt;archetype&gt;/&lt;id&gt;.txt</c>, with vanilla.jsonl beside them.</summary>
    public string DecksFolder { get; set; } = "../decks";

    /// <summary>Art, scans, symbols and catalog.json, as tools/sync_card_art.py writes them.</summary>
    public string AssetsRoot { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MTGDuel", "assets");

    /// <summary>One JSONL file per game played.</summary>
    public string LogsFolder { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MTGDuel", "games");

    /// <summary>The decks players build in the deck builder, one JSON file each.</summary>
    public string UserDecksFolder { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MTGDuel", "decks");

    /// <summary>Bug reports written from the duel screen in debug mode, each with a copy of its game's log.</summary>
    public string ReportsFolder { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MTGDuel", "reports");

    /// <summary>How long the screen holds after a bot does something visible (casts, attacks, plays a land), so a human can follow it.</summary>
    public int BotActionDelayMs { get; set; } = 700;

    /// <summary>A game is drawn when it reaches this turn.</summary>
    public int MaxTurns { get; set; } = 200;

    /// <summary>The paths made absolute, relative ones against <paramref name="root"/> (the content root: the project folder under <c>dotnet run</c>).</summary>
    public void ResolveAgainst(string root)
    {
        string Full(string path) => Path.IsPathRooted(path) ? path : Path.GetFullPath(Path.Combine(root, path));
        (RulesPath, DecksFolder, AssetsRoot, LogsFolder) = (Full(RulesPath), Full(DecksFolder), Full(AssetsRoot), Full(LogsFolder));
        (UserDecksFolder, ReportsFolder) = (Full(UserDecksFolder), Full(ReportsFolder));
    }
}
