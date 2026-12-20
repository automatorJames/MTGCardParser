using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using MTGDuel.Server.Logs;

namespace MTGDuel.Server.Playtest;

/// <summary>
/// A report as the dashboard lists it: who filed it (<see cref="Source"/>: null for a person at the duel screen,
/// ai-playtest, ai-audit or invariant; <see cref="Agent"/>: the platform and model, "human", or "unknown" for older AI
/// reports that didn't record it), the cards and a line saying what went wrong.
/// </summary>
public sealed record BugRow(string File, string Title, string Category, string Status, string Source, DateTime CreatedUtc, DateTime? UpdatedUtc, string MatchId,
    int Turn, IReadOnlyList<string> Cards, string Agent, string Summary, string LogCopy);

/// <summary>
/// A playtest game: a match the AI playtests played (a folder in the playtests folder). From the runner's game.json when it
/// wrote one (adapters, models, tokens, times), otherwise from the game's log alone (older games, played by sub-agents).
/// <see cref="AuditStatus"/>: the audit's status as the runner recorded it (ok, error), or null when it wasn't audited;
/// <see cref="Cost"/>: what its player and auditor cost (<see cref="PlaytestCosts"/>); both only for the runner's games.
/// </summary>
public sealed record PlaytestGame(string Match, DateTime FinishedUtc, bool Ended, string Commit, string Run, int? Batch, string Player, string PlayerModel, string PlayerEffort,
    string Auditor, string AuditorModel, string AuditorEffort, double? PlayMinutes, double? AuditMinutes, long? PlayTokens, long? AuditTokens, long? ToolChars,
    double? CostUsd, string Mine, string Theirs, DateTime? StartedUtc = null, string AuditStatus = null, GameCost Cost = null)
{
    /// <summary>Whether its audit finished (false: never audited, or the audit failed or was cut short).</summary>
    public bool Audited => AuditStatus == "ok";
}

/// <summary>A bucket of the bugs-per-game trend: the games finished in it and the reports they produced, by who filed them.</summary>
public sealed record TrendBucket(string Label, DateTime StartUtc, DateTime EndUtc, int Games, int Playtest, int Audit, int Invariant, IReadOnlyList<string> Commits);

/// <summary>An engine round committed (its commit's subject starts "Engine round N"), to mark on the trend's time axis.</summary>
public sealed record RoundMark(int Round, string Commit, DateTime AtUtc);

/// <summary>
/// What the playtest dashboard counts: the playtest games, the reports (read once per file and change), the trend of
/// reports per game, the totals, the agents' costs, the cards reports name most, and the invariant checks' recent
/// findings. Everything is read from the files the server and the runner already write.
/// </summary>
public sealed partial class PlaytestStats(DuelSettings settings)
{
    readonly ConcurrentDictionary<string, (DateTime Written, long Length, JsonReport Report)> _reports = new();
    readonly ConcurrentDictionary<string, (DateTime Written, long Length, LogFacts Facts)> _logs = new();

    /// <summary>A report's fields the dashboard uses.</summary>
    public sealed record JsonReport(string File, string Title, string Category, string Status, string Source, DateTime CreatedUtc, DateTime? UpdatedUtc, string MatchId,
        int Turn, IReadOnlyList<string> Cards, string AgentPlatform, string AgentModel, string Via, string Expected, string Actual, string Description, string LogCopy);

    sealed record LogFacts(string Match, string Commit, bool Ended);

    public IReadOnlyList<JsonReport> Reports()
    {
        var folder = settings.ReportsFolder;
        if (!Directory.Exists(folder))
            return [];
        var seen = new HashSet<string>();
        var list = new List<JsonReport>();
        foreach (var path in Directory.EnumerateFiles(folder, "*.json"))
        {
            seen.Add(path);
            var info = new FileInfo(path);
            if (_reports.TryGetValue(path, out var cached) && cached.Written == info.LastWriteTimeUtc && cached.Length == info.Length)
            {
                if (cached.Report is not null)
                    list.Add(cached.Report);
                continue;
            }
            var report = ReadReport(path);
            _reports[path] = (info.LastWriteTimeUtc, info.Length, report);
            if (report is not null)
                list.Add(report);
        }
        foreach (var gone in _reports.Keys.Where(x => !seen.Contains(x)).ToList())
            _reports.TryRemove(gone, out _);
        return list;
    }

    static string Str(JsonElement e, string name) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    static JsonElement Obj(JsonElement e, string name) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) ? v : default;

    [GeneratedRegex(@"^Cards: (.+)$", RegexOptions.Multiline)]
    private static partial Regex CardsLine();

    public static JsonReport ReadReport(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var document = JsonDocument.Parse(stream);
            var root = document.RootElement;
            if (Str(root, "title") is not { } title)
                return null;
            var position = Obj(root, "position");
            var client = Obj(root, "client");
            var structured = Obj(client, "structured");
            var description = Str(root, "description") ?? "";
            IReadOnlyList<string> cards = Obj(structured, "cards") is { ValueKind: JsonValueKind.Array } array
                ? array.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()).ToList()
                : CardsLine().Match(description) is { Success: true } m ? ReportCheck.Cards(m.Groups[1].Value) : [];
            var agent = Obj(root, "agent");
            // Older audits (the server's own auditor) said only their model; it ran on Claude Code.
            var platform = Str(agent, "platform") ?? (Str(root, "model") is not null ? "claude-code" : null);
            var model = Str(agent, "model") ?? Str(root, "model");
            DateTime? Date(string name) => Obj(root, name) is { ValueKind: JsonValueKind.String } d && d.TryGetDateTime(out var t) ? t.ToUniversalTime() : null;
            return new JsonReport(Path.GetFileName(path), title, Str(root, "category"), Str(root, "status") ?? BugReports.Open, Str(root, "source"),
                Date("createdUtc") ?? File.GetCreationTimeUtc(path), Date("updatedUtc"), Str(position, "matchId"),
                Obj(position, "turn") is { ValueKind: JsonValueKind.Number } turn ? turn.GetInt32() : 0, cards, platform, model, Str(client, "via"),
                Str(structured, "expected"), Str(structured, "actual"), description, Str(root, "logCopy"));
        }
        catch (Exception ex) when (ex is JsonException or IOException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    readonly ConcurrentDictionary<string, (DateTime Written, long Length, JsonElement? Manifest)> _manifests = new();

    /// <summary>The runner's game.json of a match, if it wrote one (read again only when it changes).</summary>
    JsonElement? Manifest(string folder)
    {
        var path = Path.Combine(folder, "game.json");
        var info = new FileInfo(path);
        if (!info.Exists)
            return null;
        if (_manifests.TryGetValue(path, out var cached) && cached.Written == info.LastWriteTimeUtc && cached.Length == info.Length)
            return cached.Manifest;
        JsonElement? manifest = null;
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var document = JsonDocument.Parse(stream);
            manifest = document.RootElement.Clone();
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
        }
        _manifests[path] = (info.LastWriteTimeUtc, info.Length, manifest);
        return manifest;
    }

    /// <summary>
    /// The runner's games (those with a game.json), by match, without reading the game logs: what the dashboard shows of
    /// each game of a run (its cost and whether it was audited) every few seconds.
    /// </summary>
    public IReadOnlyDictionary<string, PlaytestGame> RunnerGames()
    {
        var folder = settings.PlaytestsFolder;
        var games = new Dictionary<string, PlaytestGame>();
        if (!Directory.Exists(folder))
            return games;
        foreach (var game in Directory.EnumerateDirectories(folder))
            if (Manifest(game) is { } manifest && FromManifest(Path.GetFileName(game), manifest, null) is { } read)
                games[read.Match] = read;
        return games;
    }

    /// <summary>A game from its game.json (null if the runner hadn't finished with it).</summary>
    static PlaytestGame FromManifest(string match, JsonElement manifest, LogFacts facts)
    {
        static DateTime? Date(JsonElement e, string name) => Obj(e, name) is { ValueKind: JsonValueKind.String } f && f.TryGetDateTime(out var at) ? at.ToUniversalTime() : null;
        if (Date(manifest, "finishedUtc") is not { } finished)
            return null;
        var started = Date(manifest, "startedUtc");
        var play = Obj(manifest, "play");
        var audit = Obj(manifest, "audit");
        static double? Minutes(JsonElement usage) => Obj(usage, "seconds") is { ValueKind: JsonValueKind.Number } s ? s.GetDouble() / 60 : null;
        long? chars = Obj(Obj(manifest, "server"), "tools") is { ValueKind: JsonValueKind.Object } tools
            ? tools.EnumerateObject().Sum(x => Obj(x.Value, "chars") is { ValueKind: JsonValueKind.Number } n ? n.GetInt64() : 0) : null;
        // The play is priced at the hour it started; the audit at the hour it ended (it ran last).
        var playCost = PlaytestCosts.Of(play, Str(manifest, "playerModel"), started ?? finished);
        var auditCost = PlaytestCosts.Of(audit, Str(manifest, "auditorModel"), finished);
        var cost = new GameCost(playCost, auditCost, Cost.Sum(playCost, auditCost), PlaytestCosts.Tokens(play), PlaytestCosts.Tokens(audit),
            Str(play, "model") ?? Str(manifest, "playerModel"), Str(audit, "model") ?? Str(manifest, "auditorModel"));
        var reported = Obj(play, "costUsd") is { ValueKind: JsonValueKind.Number } || Obj(audit, "costUsd") is { ValueKind: JsonValueKind.Number };
        return new PlaytestGame(match, finished, facts?.Ended ?? false, facts?.Commit, Str(manifest, "run"),
            Obj(manifest, "batch") is { ValueKind: JsonValueKind.Number } b ? b.GetInt32() : null,
            Str(manifest, "player"), Str(manifest, "playerModel"), Str(manifest, "playerEffort"), Str(manifest, "auditor"), Str(manifest, "auditorModel"),
            Str(manifest, "auditorEffort"), Minutes(play), Minutes(audit), PlaytestCosts.Tokens(play), PlaytestCosts.Tokens(audit), chars,
            reported ? cost.Total?.Usd : null, Str(manifest, "mine"), Str(manifest, "theirs"), started,
            audit.ValueKind == JsonValueKind.Object ? Str(audit, "status") ?? "ok" : null, cost);
    }

    [GeneratedRegex(@"^\d{8}-\d{6}-(?<match>[0-9a-f]+)-g\d+\.jsonl$")]
    private static partial Regex LogName();

    LogFacts Facts(string path)
    {
        var info = new FileInfo(path);
        if (_logs.TryGetValue(path, out var cached) && cached.Written == info.LastWriteTimeUtc && cached.Length == info.Length)
            return cached.Facts;
        string commit = null;
        var ended = false;
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using (var reader = new StreamReader(stream, Encoding.UTF8, false, 4096, leaveOpen: true))
                if (reader.ReadLine() is { } first)
                {
                    using var header = JsonDocument.Parse(first);
                    commit = Str(header.RootElement, "engineCommit");
                }
            // The end line is the last: read the file's tail only.
            var tail = (int)Math.Min(4096, stream.Length);
            stream.Seek(-tail, SeekOrigin.End);
            var buffer = new byte[tail];
            stream.ReadExactly(buffer);
            ended = Encoding.UTF8.GetString(buffer).Contains("\"type\":\"end\"", StringComparison.Ordinal);
        }
        catch (Exception ex) when (ex is JsonException or IOException or ArgumentException)
        {
        }
        var facts = new LogFacts(LogName().Match(Path.GetFileName(path)) is { Success: true } m ? m.Groups["match"].Value : null, commit, ended);
        _logs[path] = (info.LastWriteTimeUtc, info.Length, facts);
        return facts;
    }

    /// <summary>
    /// Every playtest game finished: a game.json (the runner finished with it, whether or not the game reached its end), or,
    /// for older games, a log that reached its end. Games still being played aren't counted.
    /// </summary>
    public IReadOnlyList<PlaytestGame> Games()
    {
        var folder = settings.PlaytestsFolder;
        if (!Directory.Exists(folder))
            return [];
        var logs = Directory.Exists(settings.LogsFolder)
            ? Directory.EnumerateFiles(settings.LogsFolder, "*.jsonl").Select(x => (Path: x, Match: LogName().Match(Path.GetFileName(x))))
                .Where(x => x.Match.Success).ToLookup(x => x.Match.Groups["match"].Value, x => x.Path)
            : Enumerable.Empty<string>().ToLookup(x => x, x => x);
        var games = new List<PlaytestGame>();
        foreach (var game in Directory.EnumerateDirectories(folder))
        {
            var match = Path.GetFileName(game);
            var log = logs[match].OrderBy(x => x, StringComparer.Ordinal).LastOrDefault();
            var facts = log is null ? null : Facts(log);
            if (Manifest(game) is { } manifest)
            {
                if (FromManifest(match, manifest, facts) is { } read)
                    games.Add(read);
            }
            else if (facts is { Ended: true })
                games.Add(new PlaytestGame(match, File.GetLastWriteTimeUtc(log), true, facts.Commit, null, null, null, null, null, null, null, null, null, null, null, null, null,
                    null, null, null));
        }
        return games.OrderBy(x => x.FinishedUtc).ToList();
    }

    /// <summary>Who filed a report, in a few words: "human", the platform and model, the server's checks, or "unknown".</summary>
    public static string AgentOf(JsonReport report, IReadOnlyDictionary<string, PlaytestGame> games)
    {
        static string Join(string platform, string model) => model is null ? platform : $"{platform} · {model}";
        switch (report.Source)
        {
            case null:
                return "human";
            case PlaytestSessions.Source:
                return "server checks";
        }
        if (report.AgentPlatform is not null)
            return Join(report.AgentPlatform, report.AgentModel);
        if (report.MatchId is not null && games.TryGetValue(report.MatchId, out var game))
        {
            if (report.Source == Audit.GameAuditor.Source && game.Auditor is not null)
                return Join(game.Auditor, game.AuditorModel ?? "default");
            if (game.Player is not null)
                return Join(game.Player, game.PlayerModel ?? "default");
        }
        return report.Via == "assistant" ? "claude-code (duel assistant) · unknown" : "unknown";
    }

    /// <summary>A line saying what went wrong: what happened against what should have, or the description's first line.</summary>
    public static string SummaryOf(JsonReport report)
    {
        if (report.Actual is { Length: > 0 } actual)
            return Clip(report.Expected is { Length: > 0 } expected ? $"{actual} (expected: {expected})" : actual);
        var line = report.Description.Split('\n').Select(x => x.Trim()).FirstOrDefault(x => x.Length > 0 && !x.StartsWith("Cards:") && !x.StartsWith("Log:")) ?? "";
        return Clip(line);
    }

    static string Clip(string text) => text.Length <= 240 ? text : text[..237] + "…";

    public static bool IsOpen(string status) => status is BugReports.Open or BugReports.Reopened;

    /// <summary>The open and reopened reports, newest first.</summary>
    public IReadOnlyList<BugRow> OpenBugs(IReadOnlyList<JsonReport> reports, IReadOnlyDictionary<string, PlaytestGame> games) =>
        reports.Where(x => IsOpen(x.Status)).OrderByDescending(x => x.CreatedUtc)
            .Select(x => new BugRow(x.File, x.Title, x.Category, x.Status, x.Source, x.CreatedUtc, x.UpdatedUtc, x.MatchId, x.Turn, x.Cards, AgentOf(x, games), SummaryOf(x), x.LogCopy))
            .ToList();

    /// <summary>The start of a timeframe ("24h", "7d", "30d", "90d", "all").</summary>
    public static DateTime? Since(string range, DateTime now) => range switch
    {
        "24h" => now.AddHours(-24),
        "7d" => now.AddDays(-7),
        "30d" => now.AddDays(-30),
        "90d" => now.AddDays(-90),
        _ => null,
    };

    /// <summary>
    /// Reports per game: the games finished in the timeframe, bucketed by hour, day or batch (a run's batch number, or its
    /// run, or for older games a cluster of games with no gap of more than 45 minutes), each with the reports its games
    /// produced by who filed them. A report a game's agents tried to file but the server refused as a duplicate was never
    /// saved, so it isn't counted.
    /// </summary>
    public static IReadOnlyList<TrendBucket> Trend(IReadOnlyList<PlaytestGame> games, IReadOnlyList<JsonReport> reports, DateTime? since, string bucket)
    {
        var shown = games.Where(x => since is null || x.FinishedUtc >= since).OrderBy(x => x.FinishedUtc).ToList();
        var byMatch = reports.Where(x => x.MatchId is not null).ToLookup(x => x.MatchId);
        var groups = new List<(string Label, List<PlaytestGame> Games)>();
        switch (bucket)
        {
            case "batch":
            {
                (string Label, List<PlaytestGame> Games) current = default;
                PlaytestGame last = null;
                foreach (var game in shown)
                {
                    var key = game.Batch is int b ? $"batch {b}" : game.Run is { } run ? $"run {run}" : null;
                    var same = current.Games is not null && last is not null &&
                        (key is not null ? key == current.Label : current.Label.StartsWith("games of", StringComparison.Ordinal) && game.FinishedUtc - last.FinishedUtc <= TimeSpan.FromMinutes(45));
                    if (!same)
                    {
                        current = (key ?? $"games of {game.FinishedUtc:yyyy-MM-dd HH:mm}", []);
                        groups.Add(current);
                    }
                    current.Games.Add(game);
                    last = game;
                }
                break;
            }
            case "hour":
                groups.AddRange(shown.GroupBy(x => new DateTime(x.FinishedUtc.Year, x.FinishedUtc.Month, x.FinishedUtc.Day, x.FinishedUtc.Hour, 0, 0, DateTimeKind.Utc))
                    .Select(x => ($"{x.Key:yyyy-MM-dd HH}:00", x.ToList())));
                break;
            default:
                groups.AddRange(shown.GroupBy(x => x.FinishedUtc.Date).Select(x => ($"{x.Key:yyyy-MM-dd}", x.ToList())));
                break;
        }
        return groups.Select(g =>
        {
            var filed = g.Games.SelectMany(x => byMatch[x.Match]).ToList();
            return new TrendBucket(g.Label, g.Games.Min(x => x.FinishedUtc), g.Games.Max(x => x.FinishedUtc), g.Games.Count,
                filed.Count(x => x.Source == Assistant.DuelAssistant.PlaytestSource), filed.Count(x => x.Source == Audit.GameAuditor.Source),
                filed.Count(x => x.Source == PlaytestSessions.Source),
                g.Games.Select(x => x.Commit?.Replace("+dirty", "")).Where(x => x is not null).Distinct().ToList());
        }).ToList();
    }

    // The engine rounds committed, from git (cached for ten minutes).
    (DateTime At, IReadOnlyList<RoundMark> Marks) _rounds;
    readonly Lock _roundsLock = new();

    [GeneratedRegex(@"^Engine round (\d+)")]
    private static partial Regex RoundSubject();

    public IReadOnlyList<RoundMark> Rounds()
    {
        lock (_roundsLock)
        {
            if (_rounds.Marks is not null && DateTime.UtcNow - _rounds.At < TimeSpan.FromMinutes(10))
                return _rounds.Marks;
            var marks = new List<RoundMark>();
            if (settings.SourceRoot is { } root)
                try
                {
                    var start = new ProcessStartInfo("git", "log --no-merges -n 4000 --format=%H%x09%cI%x09%s") { WorkingDirectory = root, RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
                    using var git = Process.Start(start);
                    foreach (var line in git!.StandardOutput.ReadToEnd().Split('\n'))
                    {
                        var parts = line.Split('\t');
                        if (parts.Length == 3 && RoundSubject().Match(parts[2]) is { Success: true } m && DateTime.TryParse(parts[1], out var at))
                            marks.Add(new RoundMark(int.Parse(m.Groups[1].Value), parts[0], at.ToUniversalTime()));
                    }
                    git.WaitForExit(5000);
                }
                catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
                {
                }
            _rounds = (DateTime.UtcNow, marks.OrderBy(x => x.AtUtc).ToList());
            return _rounds.Marks;
        }
    }

    /// <summary>Per player and per auditor (adapter and model): games, minutes and tokens a game, tool output, cost a game (reported or estimated), and reports a game.</summary>
    public static IReadOnlyList<object> Agents(IReadOnlyList<PlaytestGame> games, IReadOnlyList<JsonReport> reports)
    {
        var byMatch = reports.Where(x => x.MatchId is not null).ToLookup(x => x.MatchId);
        // A cost a game: over the games whose cost is known (reported or estimated).
        static double? AvgCost(IEnumerable<Cost> costs) => costs.Where(x => x is not null).Select(x => x.Usd).DefaultIfEmpty(double.NaN).Average() is var a && double.IsNaN(a) ? null : Math.Round(a, 4);
        static double? Avg(IEnumerable<double?> values) => values.Where(x => x is not null).Select(x => x!.Value).DefaultIfEmpty(double.NaN).Average() is var a && double.IsNaN(a) ? null : Math.Round(a, 1);
        var players = games.Where(x => x.Player is not null).GroupBy(x => (x.Player, Model: x.PlayerModel ?? "default", Effort: x.PlayerEffort ?? "default")).Select(g => (object)new
        {
            role = "player", adapter = g.Key.Player, model = g.Key.Model, effort = g.Key.Effort, games = g.Count(), ended = g.Count(x => x.Ended),
            minutes = Avg(g.Select(x => x.PlayMinutes)), tokens = Avg(g.Select(x => (double?)x.PlayTokens)), toolChars = Avg(g.Select(x => (double?)x.ToolChars)),
            costUsd = AvgCost(g.Select(x => x.Cost?.Play)), costEstimated = g.Any(x => x.Cost?.Play is { Estimated: true }),
            reportsPerGame = Math.Round(g.Sum(x => byMatch[x.Match].Count(r => r.Source is Assistant.DuelAssistant.PlaytestSource or Audit.GameAuditor.Source)) / (double)g.Count(), 2),
        });
        var auditors = games.Where(x => x.Auditor is not null).GroupBy(x => (x.Auditor, Model: x.AuditorModel ?? "default", Effort: x.AuditorEffort ?? "default")).Select(g => (object)new
        {
            role = "auditor", adapter = g.Key.Auditor, model = g.Key.Model, effort = g.Key.Effort, games = g.Count(), ended = g.Count(x => x.Ended),
            minutes = Avg(g.Select(x => x.AuditMinutes)), tokens = Avg(g.Select(x => (double?)x.AuditTokens)), toolChars = (double?)null,
            costUsd = AvgCost(g.Select(x => x.Cost?.Audit)), costEstimated = g.Any(x => x.Cost?.Audit is { Estimated: true }),
            reportsPerGame = Math.Round(g.Sum(x => byMatch[x.Match].Count(r => r.Source == Audit.GameAuditor.Source)) / (double)g.Count(), 2),
        });
        return players.Concat(auditors).ToList();
    }
}
