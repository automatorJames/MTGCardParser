namespace ArenaMonitor.Services;

/// <summary>
/// Where the monitor reads from. Home is the training home ConsoleUtility and the workers' tools share
/// (<c>%LocalAppData%\MTGBotWorker</c>): <c>keys.json</c> (the workers), <c>runs\</c> (each run's record, see
/// ConsoleUtility's RunLog) and <c>current\</c> (the worker build the arena rolls out). Repository is the checkout whose
/// bot notes (BOT-ROADMAP.md and the rest) the Docs pages show: by default the folder above this project's.
/// </summary>
public sealed class MonitorPaths
{
    public string Home { get; }
    public string Runs => Path.Combine(Home, "runs");
    public string Keys => Path.Combine(Home, "keys.json");
    public string CurrentWorker => Path.Combine(Home, "current", "MTGBotWorker.exe");
    public string? Repository { get; }

    public MonitorPaths(IConfiguration configuration, IWebHostEnvironment environment)
    {
        var home = configuration["Monitor:Home"];
        Home = string.IsNullOrWhiteSpace(home)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MTGBotWorker")
            : home;
        var repository = configuration["Monitor:Repository"];
        Repository = !string.IsNullOrWhiteSpace(repository) ? repository : FindRepository(environment.ContentRootPath);
    }

    static string? FindRepository(string start)
    {
        for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "BOT-ROADMAP.md")))
                return dir.FullName;
        return null;
    }
}
