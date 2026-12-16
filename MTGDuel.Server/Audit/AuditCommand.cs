using MTGDuel.Server.Assistant;
using MTGDuel.Server.Cards;
using MTGDuel.Server.Decks;

namespace MTGDuel.Server.Audit;

/// <summary>
/// <c>MTGDuel.Server audit [--model opus] [--effort medium] [--force] [--digest-only] [--latest N] [log ...] [--Duel:Setting=value ...]</c>:
/// audits saved games (every log in the logs folder when none is named) and files what it finds as reports. Doesn't
/// start the web server.
/// </summary>
public static class AuditCommand
{
    public static async Task<int> Run(string[] args)
    {
        string model = "opus", effort = "medium";
        bool force = false, digestOnly = false;
        int? latest = null;
        List<string> logs = [], config = [];
        for (var i = 0; i < args.Length; i++)
            switch (args[i])
            {
                case "--model": model = args[++i]; break;
                case "--effort": effort = args[++i]; break;
                case "--force": force = true; break;
                case "--digest-only": digestOnly = true; break;
                case "--latest": latest = int.Parse(args[++i]); break;
                case var a when a.StartsWith("--", StringComparison.Ordinal): config.Add(a); break;
                default: logs.Add(args[i]); break;
            }
        var builder = WebApplication.CreateBuilder([.. config]);
        var settings = builder.Configuration.GetSection("Duel").Get<DuelSettings>() ?? new DuelSettings();
        settings.ResolveAgainst(builder.Environment.ContentRootPath);
        if (logs.Count == 0)
            logs = Directory.Exists(settings.LogsFolder)
                ? Directory.EnumerateFiles(settings.LogsFolder, "*.jsonl").Where(x => new FileInfo(x).Length > 0).OrderBy(x => x).ToList()
                : [];
        if (latest is { } n)
            logs = logs.TakeLast(n).ToList();
        logs = logs.Select(x => File.Exists(x) ? x : Path.Combine(settings.LogsFolder, x)).ToList();

        Console.WriteLine($"Loading rules from {settings.RulesPath}…");
        var decks = new DeckCatalog(settings.RulesPath, settings.DecksFolder);
        var cards = new CardCatalog(settings.AssetsRoot);
        var agent = new LocalAgent(new() { ClaudePath = settings.ClaudePath, Model = model, Effort = effort });
        var auditor = new GameAuditor(settings, decks, cards, agent, settings.SourceRoot, model, effort, Console.WriteLine);
        Console.WriteLine($"Auditing {logs.Count} game(s) with {model} ({effort}); reports to {settings.ReportsFolder}, digests to {auditor.Folder}");
        var filed = await auditor.Audit(logs, force, digestOnly, CancellationToken.None);
        Console.WriteLine($"Done: {filed} report(s) filed.");
        return 0;
    }
}
