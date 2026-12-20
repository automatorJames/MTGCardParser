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

    /// <summary>The deck library's database: decks gathered from the net and generated for playtests (tools/decklib), in the Magic database beside the card definitions; read only.</summary>
    public string LibraryConnectionString { get; set; } = "Server=localhost;Database=Magic;Integrated Security=True;TrustServerCertificate=True";

    /// <summary>Bug reports written from the duel screen in debug mode, each with a copy of its game's log.</summary>
    public string ReportsFolder { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MTGDuel", "reports");

    /// <summary>Where each match in progress is saved, so a restart of the server resumes it (Play/MatchRecord.cs).</summary>
    public string MatchesFolder { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MTGDuel", "matches");

    /// <summary>The AI playtests' per-match folders (tools/playtest): the playtester's notes, the invariant checks' findings, the runner's working files.</summary>
    public string PlaytestsFolder { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MTGDuel", "playtests");

    /// <summary>
    /// The playtest runs' state files (tools/playtest/playtest.py writes one a run, with its log and stop file beside it),
    /// and the orchestrators' registrations: what the playtest dashboard shows.
    /// </summary>
    public string PlaytestRunsFolder { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MTGDuel", "playtest-runs");

    /// <summary>The playtest runner the dashboard starts runs with: by default tools/playtest/playtest.py in <see cref="SourceRoot"/>.</summary>
    public string PlaytestRunner { get; set; }

    /// <summary>The Python the runner runs on.</summary>
    public string PythonPath { get; set; } = File.Exists("C:/Users/James/AppData/Local/Programs/Python/Python312/python.exe")
        ? "C:/Users/James/AppData/Local/Programs/Python/Python312/python.exe" : "python";

    /// <summary>The debug assistant's working folders (one per match: its system prompt, MCP config and the CLI's sessions).</summary>
    public string AssistantFolder { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MTGDuel", "assistant");

    /// <summary>The model and effort the debug assistant runs on, as the Claude Code CLI's <c>--model</c> and <c>--effort</c> take them.</summary>
    public string AssistantModel { get; set; } = "opus";

    /// <summary>Whether the playtesting assistant says a few words at the end of each stretch of play when it found nothing (off: it stays quiet until there's something to say).</summary>
    public bool AssistantCheckIns { get; set; }
    public string AssistantEffort { get; set; } = "medium";

    /// <summary>The engine build recorded in game logs, when the server doesn't run from the repository (the published service: Service/publish.ps1 writes it); otherwise git is asked.</summary>
    public string EngineCommit { get; set; }

    /// <summary>The full path of the claude executable, when it isn't on the PATH.</summary>
    public string ClaudePath { get; set; }

    /// <summary>The repository the assistant may read the source of: by default the one holding the server (the folder with MTGCardParser.sln above it); none if there isn't one.</summary>
    public string SourceRoot { get; set; }

    /// <summary>How long the screen holds after a bot does something visible (casts, attacks, plays a land), so a human can follow it.</summary>
    public int BotActionDelayMs { get; set; } = 700;

    /// <summary>A game is drawn when it reaches this turn.</summary>
    public int MaxTurns { get; set; } = 200;

    /// <summary>The paths made absolute, relative ones against <paramref name="root"/> (the content root: the project folder under <c>dotnet run</c>).</summary>
    public void ResolveAgainst(string root)
    {
        string Full(string path) => Path.IsPathRooted(path) ? path : Path.GetFullPath(Path.Combine(root, path));
        (RulesPath, DecksFolder, AssetsRoot, LogsFolder) = (Full(RulesPath), Full(DecksFolder), Full(AssetsRoot), Full(LogsFolder));
        (UserDecksFolder, ReportsFolder, AssistantFolder, MatchesFolder) = (Full(UserDecksFolder), Full(ReportsFolder), Full(AssistantFolder), Full(MatchesFolder));
        (PlaytestsFolder, PlaytestRunsFolder) = (Full(PlaytestsFolder), Full(PlaytestRunsFolder));
        PlaytestRunner = PlaytestRunner is null ? null : Full(PlaytestRunner);
        SourceRoot = SourceRoot is null ? Repository(root) : Full(SourceRoot);
    }

    static string Repository(string from)
    {
        for (var folder = new DirectoryInfo(from); folder is not null; folder = folder.Parent)
            if (File.Exists(Path.Combine(folder.FullName, "MTGCardParser.sln")))
                return folder.FullName;
        return null;
    }
}
