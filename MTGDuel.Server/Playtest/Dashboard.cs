using System.Diagnostics;
using System.Text.Json;
using MTGDuel.Server.Hubs;

namespace MTGDuel.Server.Playtest;

/// <summary>An adapter the runner has, whether it can run here (and why not), and the models and efforts the dashboard suggests for it (with a word on the efforts, if any).</summary>
public sealed record AdapterInfo(string Name, bool Available, string Why, IReadOnlyList<string> Models, IReadOnlyList<string> Efforts, string DefaultModel, string EffortNote = null);

/// <summary>Which adapters can run here, as the runner says (<c>playtest.py adapters --json</c>), asked at most every five minutes.</summary>
public sealed class AdapterCheck(PlaytestRuns runs)
{
    readonly Lock _lock = new();
    (DateTime At, IReadOnlyList<AdapterInfo> Adapters, string Problem) _last;
    Task _checking;

    /// <summary>The last answer (empty until the first check is done); a check is started when it's old or asked for.</summary>
    public (IReadOnlyList<AdapterInfo> Adapters, string Problem, DateTime? At) Get(bool refresh = false)
    {
        lock (_lock)
        {
            if ((refresh || _last.Adapters is null || DateTime.UtcNow - _last.At > TimeSpan.FromMinutes(5)) && _checking is not { IsCompleted: false })
                _checking = Task.Run(Check);
            return (_last.Adapters ?? [], _last.Problem, _last.Adapters is null ? null : _last.At);
        }
    }

    public Task Pending
    {
        get
        {
            lock (_lock)
                return _checking ?? Task.CompletedTask;
        }
    }

    void Check()
    {
        var (python, runner, problem) = runs.Runner();
        IReadOnlyList<AdapterInfo> adapters = [];
        if (problem is null)
            try
            {
                var start = new ProcessStartInfo(python) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = Path.GetDirectoryName(runner)! };
                foreach (var arg in new[] { "-I", "-X", "utf8", runner, "adapters", "--json" })
                    start.ArgumentList.Add(arg);
                using var process = Process.Start(start)!;
                var error = process.StandardError.ReadToEndAsync();
                var output = process.StandardOutput.ReadToEnd();
                process.WaitForExit(60_000);
                adapters = JsonSerializer.Deserialize<List<AdapterInfo>>(output, PlaytestRuns.Json) ?? [];
                if (adapters.Count == 0)
                    problem = "The runner listed no adapters: " + error.Result.Trim();
            }
            catch (Exception ex) when (ex is JsonException or System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
            {
                problem = $"Couldn't ask the runner for its adapters: {ex.Message}";
            }
        lock (_lock)
            _last = (DateTime.UtcNow, adapters, problem);
    }
}

/// <summary>
/// The playtest dashboard's endpoints (the client's #/playtest page): what's being played and by whom, the orchestrator,
/// the runs (start, stop, their logs), the open reports and the bugs-per-game trend.
/// </summary>
public static class Dashboard
{
    public static void Map(WebApplication app)
    {
        var settings = app.Services.GetRequiredService<DuelSettings>();
        // Where the runner keeps its runs and games, so one started by hand against this server writes where it looks.
        app.MapGet("/api/playtest/config", () => new { runsFolder = settings.PlaytestRunsFolder, playtestsFolder = settings.PlaytestsFolder });

        app.MapGet("/api/playtest/dashboard", (PlaytestRuns runs, Orchestrators orchestrators, MatchRegistry matches, PlaytestSessions sessions, AdapterCheck adapters, EngineInfo engine,
            PlaytestStats stats) =>
        {
            runs.Sweep();
            var all = runs.All();
            var (list, problem, checkedAt) = adapters.Get();
            var games = stats.RunnerGames();
            var auditing = AuditPhases(all);
            return new
            {
                nowUtc = DateTime.UtcNow,
                engine = engine.Commit,
                orchestrators = orchestrators.All(),
                runs = all.Take(40).Select(x => RunView(x, games, auditing)).ToList(),
                audits = Unaudited(games, all, matches),
                live = Live(all, matches, sessions, runs),
                adapters = list,
                adaptersProblem = problem,
                adaptersCheckedUtc = checkedAt,
                runnerProblem = runs.Runner().Problem,
            };
        });

        app.MapGet("/api/playtest/bugs", (PlaytestStats stats) =>
        {
            var games = stats.Games().GroupBy(x => x.Match).ToDictionary(x => x.Key, x => x.Last());
            return stats.OpenBugs(stats.Reports(), games);
        });

        app.MapGet("/api/playtest/stats", (string range, string bucket, PlaytestStats stats) =>
        {
            var now = DateTime.UtcNow;
            var since = PlaytestStats.Since(range ?? "7d", now);
            var games = stats.Games();
            var reports = stats.Reports();
            var inRange = games.Where(x => since is null || x.FinishedUtc >= since).ToList();
            var matchesInRange = inRange.Select(x => x.Match).ToHashSet();
            var filed = reports.Where(x => since is null || x.CreatedUtc >= since).ToList();
            var fromGames = reports.Where(x => x.MatchId is not null && matchesInRange.Contains(x.MatchId)).ToList();
            int Count(IEnumerable<PlaytestStats.JsonReport> r, string source) => r.Count(x => x.Source == source);
            var ai = Count(fromGames, Assistant.DuelAssistant.PlaytestSource) + Count(fromGames, Audit.GameAuditor.Source);
            return new
            {
                range = range ?? "7d",
                sinceUtc = since,
                trend = PlaytestStats.Trend(games, reports, since, bucket ?? "day"),
                rounds = stats.Rounds().Where(x => since is null || x.AtUtc >= since).ToList(),
                totals = new
                {
                    games = inRange.Count,
                    gamesEnded = inRange.Count(x => x.Ended),
                    gamesAllTime = games.Count,
                    playtest = Count(fromGames, Assistant.DuelAssistant.PlaytestSource),
                    audit = Count(fromGames, Audit.GameAuditor.Source),
                    invariant = Count(fromGames, PlaytestSessions.Source),
                    bugsPerGame = inRange.Count == 0 ? (double?)null : Math.Round(ai / (double)inRange.Count, 2),
                    filed = filed.Count,
                    filedByHumans = filed.Count(x => x.Source is null),
                    botReports = filed.Count(x => x.Category == Logs.BugReportKinds.Bot),
                    open = reports.Count(x => x.Status == Logs.BugReports.Open),
                    reopened = reports.Count(x => x.Status == Logs.BugReports.Reopened),
                    closedInRange = reports.Count(x => Logs.BugReports.Closed(x.Status) && (since is null || (x.UpdatedUtc ?? x.CreatedUtc) >= since)),
                    addressedAllTime = reports.Count(x => x.Status == Logs.BugReports.Addressed),
                    notABugAllTime = reports.Count(x => x.Status == Logs.BugReports.NotABug),
                },
                agents = PlaytestStats.Agents(inRange, reports),
            };
        });

        app.MapPost("/api/playtest/runs", (StartRun body, PlaytestRuns runs) =>
        {
            try
            {
                var by = body.StartedBy ?? new RunStarter("human");
                return Results.Ok(RunView(runs.Start(body.Settings ?? new RunSettings(), by)));
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });
        // A bulk audit: every finished game not audited yet whose match the server still has (or those of them named).
        app.MapPost("/api/playtest/audits", (StartAudit body, PlaytestRuns runs, PlaytestStats stats, MatchRegistry matches) =>
        {
            try
            {
                var all = runs.All();
                var targets = AuditTargets(stats.RunnerGames(), all, matches.All.Select(x => x.Id).ToHashSet());
                if (body.Matches is { Count: > 0 } named)
                    targets = targets.Where(x => named.Contains(x.Match)).ToList();
                var started = runs.StartAudit(targets, body.Auditor, body.AuditorModel, body.AuditorEffort, body.Parallel ?? 1, body.StartedBy ?? new RunStarter("human"));
                return Results.Ok(RunView(started));
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });
        app.MapPost("/api/playtest/runs/{id}/stop", (string id, bool? now, PlaytestRuns runs) =>
            runs.Stop(id, now ?? false) is { } run ? Results.Ok(RunView(run)) : Results.NotFound());
        app.MapPost("/api/playtest/runs/stop-all", (PlaytestRuns runs) => new { stopped = runs.StopAll() });
        app.MapGet("/api/playtest/runs/{id}/log", (string id, PlaytestRuns runs) => runs.LogTail(id) is { } text ? Results.Text(text) : Results.NotFound());

        // Orchestrators: a coding agent running the playtest/bugfix loop says who it is and what it's doing (each post is a
        // heartbeat); DELETE (or signOff) when it stops. See PLAYTEST-LOOP.md.
        app.MapPost("/api/playtest/orchestrator", (OrchestratorPost post, Orchestrators orchestrators) =>
        {
            try
            {
                return Results.Ok(orchestrators.Post(post));
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });
        app.MapDelete("/api/playtest/orchestrator/{name}", (string name, Orchestrators orchestrators) => orchestrators.Post(new OrchestratorPost(name, SignOff: true)));
        app.MapGet("/api/playtest/adapters", async (bool? refresh, AdapterCheck adapters) =>
        {
            adapters.Get(refresh ?? false);
            await adapters.Pending;
            var (list, problem, at) = adapters.Get();
            return new { adapters = list, problem, checkedUtc = at };
        });
    }

    public sealed record StartRun(RunSettings Settings, RunStarter StartedBy = null);

    /// <summary>A bulk audit's auditor, how many at once, and optionally which games (default: every one that can be audited).</summary>
    public sealed record StartAudit(string Auditor, string AuditorModel = null, string AuditorEffort = null, int? Parallel = null, IReadOnlyList<string> Matches = null,
        RunStarter StartedBy = null);

    static object RunView(RunState run) => RunView(run, new Dictionary<string, PlaytestGame>(), new Dictionary<string, string>());

    static object RunView(RunState run, IReadOnlyDictionary<string, PlaytestGame> games, IReadOnlyDictionary<string, string> auditing)
    {
        var shown = run.Games.Select(game =>
        {
            var played = game.Match is not null && games.TryGetValue(game.Match, out var g) ? g : null;
            return new
            {
                game.Number, game.Match, game.Mine, game.Theirs, game.Phase, game.StartedUtc, game.FinishedUtc, game.Reports, game.Error,
                audit = AuditState(run, game, played, auditing),
                cost = played?.Cost,
            };
        }).ToList();
        return new
        {
            run.Id, run.Kind, run.Status, run.StartedBy, run.Settings, run.StartedUtc, run.UpdatedUtc, run.FinishedUtc, run.Pid, run.Duel, run.Events,
            alive = PlaytestRuns.Alive(run),
            done = run.Done,
            failed = run.Games.Count(x => x.Phase is "failed"),
            lost = run.Games.Count(x => x.Phase is "interrupted" or "stopped"),
            active = run.Games.Count(x => x.Active),
            queued = run.Games.Count(x => x.Phase is "queued"),
            reports = run.Games.Sum(x => x.Reports),
            // A bulk audit's cost is its audits'; a play run's, its games' (both parts).
            cost = Cost.Sum(shown.Select(x => run.IsAudit ? x.cost?.Audit : x.cost?.Total).ToArray()),
            audited = shown.Count(x => x.audit == "audited"),
            unaudited = shown.Count(x => x.audit is "none" or "failed"),
            games = shown,
        };
    }

    /// <summary>The matches a live bulk audit has queued or is auditing, with that phase.</summary>
    public static IReadOnlyDictionary<string, string> AuditPhases(IReadOnlyList<RunState> runs) =>
        runs.Where(x => x.IsLive && x.IsAudit).SelectMany(x => x.Games).Where(x => x.Pending && x.Match is not null)
            .GroupBy(x => x.Match).ToDictionary(x => x.Key, x => x.Any(g => g.Phase == "auditing") ? "auditing" : "queued");

    /// <summary>
    /// Whether a run's game has been audited: "audited", "failed" (its audit errored or was cut short), "none" (played
    /// without one), "auditing" or "queued" (by its run or a bulk audit), "pending" (still being played: its run audits it
    /// next unless it audits none), or null (it never finished: nothing to audit).
    /// </summary>
    public static string AuditState(RunState run, RunGame game, PlaytestGame played, IReadOnlyDictionary<string, string> auditing)
    {
        if (game.Match is not null && auditing.TryGetValue(game.Match, out var phase))
            return phase;
        if (game.Phase is "auditing" or "queued")
            return run.IsLive ? game.Phase : "failed";
        if (played is not null)
            return played.Audited ? "audited" : played.AuditStatus is null ? "none" : "failed";
        if (game.Phase is "setup" or "playing")
            return run.IsLive ? (run.Settings is { NoAudit: true } ? "none" : "pending") : null;
        return null;
    }

    /// <summary>
    /// The runner's finished games not audited (never, or the audit failed) that no bulk audit has queued, and of them
    /// those whose match this server still has, which can be audited: an audit reads the live match, and a finished match
    /// doesn't outlive a restart of the server. Newest first.
    /// </summary>
    public static IReadOnlyList<PlaytestRuns.AuditTarget> AuditTargets(IReadOnlyDictionary<string, PlaytestGame> games, IReadOnlyList<RunState> runs, IReadOnlySet<string> loaded) =>
        Unaudited(games, runs).Where(x => loaded.Contains(x.Match)).Select(x => new PlaytestRuns.AuditTarget(x.Match, x.Mine, x.Theirs)).ToList();

    static IEnumerable<PlaytestGame> Unaudited(IReadOnlyDictionary<string, PlaytestGame> games, IReadOnlyList<RunState> runs)
    {
        var auditing = AuditPhases(runs);
        // A game its own live run is still auditing has a game.json only once that audit ends.
        var inFlight = runs.Where(x => x.IsLive).SelectMany(x => x.Games).Where(x => x.Active && x.Match is not null).Select(x => x.Match).ToHashSet();
        return games.Values.Where(x => !x.Audited && !auditing.ContainsKey(x.Match) && !inFlight.Contains(x.Match)).OrderByDescending(x => x.FinishedUtc);
    }

    static object Unaudited(IReadOnlyDictionary<string, PlaytestGame> games, IReadOnlyList<RunState> runs, MatchRegistry matches)
    {
        var loaded = matches.All.Select(x => x.Id).ToHashSet();
        var all = Unaudited(games, runs).ToList();
        var auditable = all.Where(x => loaded.Contains(x.Match)).ToList();
        return new
        {
            auditable = auditable.Count,
            gone = all.Count - auditable.Count,
            games = auditable.Take(50).Select(x => new { x.Match, x.Mine, x.Theirs, x.FinishedUtc, x.Run, failed = x.AuditStatus is not null }).ToList(),
            running = runs.Count(x => x.IsLive && x.IsAudit),
        };
    }

    /// <summary>The games being played now: each live run's games in flight, and any other playtested match (one set up by hand or by a harness's own sub-agents).</summary>
    static IReadOnlyList<object> Live(IReadOnlyList<RunState> runs, MatchRegistry matches, PlaytestSessions sessions, PlaytestRuns stopper)
    {
        var byId = matches.All.ToDictionary(x => x.Id);
        var shown = new HashSet<string>();
        var live = new List<object>();
        object Row(string matchId, string phase, DateTime? started, RunState run, RunGame game)
        {
            byId.TryGetValue(matchId ?? "", out var match);
            var status = match?.Status();
            var session = matchId is null ? null : sessions.Existing(matchId, 0);
            var settings = run?.Settings;
            PlaytestAgent player = session?.Settings.Player ?? (settings is null ? null : new PlaytestAgent(settings.Player, settings.PlayerModel, settings.PlayerEffort));
            PlaytestAgent auditor = settings is { NoAudit: true } ? null
                : session?.Settings.Auditor ?? (settings is null ? null : new PlaytestAgent(settings.Auditor ?? settings.Player, settings.AuditorModel, settings.AuditorEffort));
            var log = match?.FlushedLogName();
            // Where the game stands, from the live match (not its log): the turn, step and whose turn, and when it last moved.
            var progress = status?.Phase is "playing" ? match.Progress : null;
            return new
            {
                match = matchId, run = run?.Id, number = game?.Number, phase, startedUtc = started ?? match?.GameStartedUtc,
                matchPhase = status?.Phase, turn = progress?.Turn, step = progress?.Step, activeSeat = progress?.ActiveSeat, activeName = progress?.ActiveName,
                stepSinceUtc = progress?.ChangedUtc, lastDecisionUtc = progress?.LastDecisionUtc,
                mine = status?.Seats.ElementAtOrDefault(0)?.Archetype ?? game?.Mine, theirs = status?.Seats.ElementAtOrDefault(1)?.Archetype ?? game?.Theirs,
                mineId = game?.Mine, theirsId = game?.Theirs,
                player, auditor, startedBy = run?.StartedBy,
                notes = session?.Notes.Count, decisions = session?.DecisionsShown, invariants = match?.Invariants?.Findings.Count,
                log,
            };
        }
        foreach (var run in runs.Where(x => x.IsLive))
            foreach (var game in run.Games.Where(x => x.Active))
            {
                live.Add(Row(game.Match, game.Phase, game.StartedUtc, run, game));
                if (game.Match is not null)
                    shown.Add(game.Match);
            }
        foreach (var match in matches.All.Where(x => x.PlaytestSeats.Count > 0 && !shown.Contains(x.Id) && x.Status().Phase is "playing" or "starting").ToList())
            if (!stopper.StopOrphan(match.Id, sessions.Existing(match.Id, 0)?.Settings.Run))
                live.Add(Row(match.Id, "playing", null, null, null));
        return live;
    }
}
