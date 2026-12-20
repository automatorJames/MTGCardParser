using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MTGDuel.Server.Hubs;

namespace MTGDuel.Server.Playtest;

/// <summary>Who started a run: a person from the dashboard ("human"), a coding agent orchestrating the playtest loop ("orchestrator", by its name), or a command line ("cli").</summary>
public sealed record RunStarter(string Kind, string Name = null);

/// <summary>
/// How a run plays its games, as tools/playtest/playtest.py takes them: <see cref="Games"/> 0 plays until stopped. The
/// player and auditor are an adapter (claude-code, codex, deepseek, …), a model (null: the adapter's default) and an effort.
/// <see cref="Resume"/>: a run the server finds orphaned after a restart is started again for the games it still owes.
/// </summary>
public sealed record RunSettings(int Games = 1, int Parallel = 1, string Player = "claude-code", string PlayerModel = null, string PlayerEffort = "low",
    string Auditor = null, string AuditorModel = null, string AuditorEffort = null, bool NoAudit = false, int? Batch = null, string Stops = "lean", int Stretch = 4,
    bool Resume = true, IReadOnlyList<string> Tags = null);

/// <summary>A game of a run. <see cref="Phase"/>: setup, playing, auditing, done, failed, stopped, interrupted; a bulk audit's games start queued.</summary>
public sealed record RunGame(int Number, string Match = null, string Mine = null, string Theirs = null, string Phase = "setup", DateTime? StartedUtc = null,
    DateTime? FinishedUtc = null, int Reports = 0, string Error = null)
{
    public static readonly IReadOnlySet<string> InFlight = new HashSet<string> { "setup", "playing", "auditing" };

    [JsonIgnore]
    public bool Active => InFlight.Contains(Phase);

    /// <summary>Not finished: in flight, or waiting its turn in a bulk audit.</summary>
    [JsonIgnore]
    public bool Pending => Active || Phase == "queued";
}

/// <summary>Something that happened to a run, said on the dashboard (a restart it survived or didn't, a stop).</summary>
public sealed record RunEvent(DateTime AtUtc, string Text);

/// <summary>
/// A playtest run as its state file says: the runner (tools/playtest/playtest.py) writes it as it goes, in the runs folder
/// (<see cref="DuelSettings.PlaytestRunsFolder"/>), and the server only writes it while no runner is alive (to mark what a
/// restart or a stop interrupted). <see cref="Status"/>: running, stopping (no more games are started), done, stopped,
/// interrupted, failed. <see cref="Kind"/>: "play" (null in older files: games played, and audited unless NoAudit) or "audit"
/// (a bulk audit of games played already: <c>playtest.py audit-run</c>, its games listed by the server as it starts).
/// </summary>
public sealed record RunState(string Id, int Pid, string Duel, RunStarter StartedBy, RunSettings Settings, string Status, DateTime StartedUtc, DateTime UpdatedUtc,
    DateTime? FinishedUtc = null, IReadOnlyList<RunGame> Games = null, IReadOnlyList<RunEvent> Events = null, string Log = null, string Kind = null, string Root = null)
{
    public const string AuditKind = "audit";

    [JsonIgnore]
    public bool IsAudit => Kind == AuditKind;

    public static readonly IReadOnlySet<string> Live = new HashSet<string> { "running", "stopping" };

    [JsonIgnore]
    public bool IsLive => Live.Contains(Status);

    public int Done => (Games ?? []).Count(x => x.Phase == "done");
}

/// <summary>
/// The playtest runs: started from the dashboard as a runner process the server launches (detached from it: a restart of
/// the server doesn't end it, and its own log file takes its output), stopped cleanly (a stop file lets it finish its
/// games; stopping now ends its process tree and the matches it was playing), and looked after across restarts: a run whose
/// runner died with the server is either started again for the games it still owes or marked interrupted, its matches
/// stopped either way.
/// </summary>
public sealed class PlaytestRuns
{
    readonly DuelSettings settings;
    readonly Action<string> stopMatch;

    public PlaytestRuns(DuelSettings settings, MatchRegistry matches, PlaytestSessions sessions, Assistant.AssistantRegistry assistants)
        : this(settings, id => StopMatch(id, matches, sessions, assistants))
    {
    }

    /// <param name="stopMatch">Ends a playtest match and puts it away (tests give their own).</param>
    public PlaytestRuns(DuelSettings settings, Action<string> stopMatch) => (this.settings, this.stopMatch) = (settings, stopMatch);

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    readonly Lock _lock = new();

    /// <summary>The server's own address, for the runners it starts (set once it's listening).</summary>
    public string SelfUrl { get; set; }

    public string Folder => settings.PlaytestRunsFolder;

    string StatePath(string id) => Path.Combine(Folder, id + ".json");

    public string StopPath(string id) => Path.Combine(Folder, id + ".stop");

    static bool ValidId(string id) => id is { Length: > 0 and < 80 } && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    /// <summary>Every run whose state file can be read, newest first.</summary>
    public IReadOnlyList<RunState> All()
    {
        if (!Directory.Exists(Folder))
            return [];
        var runs = new List<RunState>();
        foreach (var path in Directory.EnumerateFiles(Folder, "*.json"))
            if (Read(path) is { } run)
                runs.Add(run);
        return runs.OrderByDescending(x => x.StartedUtc).ToList();
    }

    public RunState Get(string id) => ValidId(id) ? Read(StatePath(id)) : null;

    static RunState Read(string path)
    {
        // The runner replaces the file whole (a rename), but a reader may still meet it mid-replace: try again briefly.
        for (var attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                var run = JsonSerializer.Deserialize<RunState>(File.ReadAllText(path), Json);
                return run?.Id is null ? null : run with { Games = run.Games ?? [], Events = run.Events ?? [] };
            }
            catch (IOException)
            {
                Thread.Sleep(30);
            }
            catch (JsonException)
            {
                return null;
            }
        }
        return null;
    }

    void Write(RunState run)
    {
        Directory.CreateDirectory(Folder);
        var path = StatePath(run.Id);
        var temporary = path + ".server.tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(run with { UpdatedUtc = DateTime.UtcNow }, Json), new UTF8Encoding(false));
        File.Move(temporary, path, overwrite: true);
    }

    /// <summary>Whether a run's runner process is alive (a python process by its id: ids are reused, so the name is checked too).</summary>
    public static bool Alive(RunState run)
    {
        if (run.Pid <= 0)
            return false;
        try
        {
            using var process = Process.GetProcessById(run.Pid);
            return !process.HasExited && process.ProcessName.Contains("python", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    /// <summary>Whether this server owns a run: its runner talks to this server (by port), so it's this server's to clean up and resume.</summary>
    public bool Ours(RunState run) => SelfUrl is null || run.Duel is null || PortOf(run.Duel) == PortOf(SelfUrl);

    static int PortOf(string url) => Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.Port : -1;

    /// <summary>Where the runner and python are, or why a run can't be started here.</summary>
    public (string Python, string Runner, string Problem) Runner()
    {
        var runner = settings.PlaytestRunner ?? (settings.SourceRoot is { } root ? Path.Combine(root, "tools", "playtest", "playtest.py") : null);
        if (runner is null || !File.Exists(runner))
            return (null, null, $"The playtest runner isn't at {runner ?? "(no source root)"}: set Duel:PlaytestRunner.");
        return (settings.PythonPath, runner, null);
    }

    /// <summary>Starts a run from the dashboard (or resumes one); returns its state as first written.</summary>
    public RunState Start(RunSettings run, RunStarter by, string resumeId = null)
    {
        var (python, runner, problem) = Runner();
        if (problem is not null)
            throw new InvalidOperationException(problem);
        if (run.Games < 0 || run.Parallel is < 1 or > 16)
            throw new ArgumentException("Games is 0 (until stopped) or more; parallel is 1 to 16.");
        Validate(run.Player, run.PlayerModel, run.PlayerEffort, run.Auditor, run.AuditorModel, run.AuditorEffort, run.Stops);
        var id = resumeId ?? $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..4]}";
        Directory.CreateDirectory(Folder);
        var log = Path.Combine(Folder, id + ".log");
        var args = new List<string> { "-I", "-X", "utf8", runner, "run", "--run-id", id, "--runs", Folder, "--log", log, "--duel", SelfUrl ?? "http://localhost:5385" };
        if (resumeId is not null)
            args.Add("--resume");
        else
        {
            args.AddRange(["--started-by", by.Kind]);
            if (by.Name is { Length: > 0 })
                args.AddRange(["--started-by-name", by.Name]);
            args.AddRange(["--games", run.Games.ToString(), "--parallel", run.Parallel.ToString(), "--player", run.Player ?? "claude-code", "--stops", run.Stops ?? "lean",
                "--stretch", run.Stretch.ToString(), "--root", settings.PlaytestsFolder]);
            void Option(string name, string value)
            {
                if (!string.IsNullOrWhiteSpace(value))
                    args.AddRange([name, value]);
            }
            Option("--player-model", run.PlayerModel);
            Option("--player-effort", run.PlayerEffort);
            Option("--auditor", run.Auditor);
            Option("--auditor-model", run.AuditorModel);
            Option("--auditor-effort", run.AuditorEffort);
            if (run.Batch is int batch)
                args.AddRange(["--batch", batch.ToString()]);
            if (run.NoAudit)
                args.Add("--no-audit");
            if (!run.Resume)
                args.Add("--no-resume");
        }
        var start = new ProcessStartInfo(python) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(runner)! };
        foreach (var arg in args)
            start.ArgumentList.Add(arg);
        // The runner writes its own state; until it has, the dashboard shows this.
        if (resumeId is null)
            Write(new RunState(id, 0, SelfUrl, by, run, "running", DateTime.UtcNow, DateTime.UtcNow, Games: [], Events: [new RunEvent(DateTime.UtcNow, $"started by {Describe(by)}")], Log: log));
        using var process = Process.Start(start) ?? throw new InvalidOperationException("The runner didn't start.");
        lock (_lock)
        {
            if (Get(id) is { Pid: 0 } written)
                Write(written with { Pid = process.Id });
        }
        return Get(id);
    }

    static void Validate(params string[] values)
    {
        foreach (var value in values)
            if (value is not null && !value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or '[' or ']' or ':' or '/'))
                throw new ArgumentException($"Not a valid setting: {value}");
    }

    /// <summary>A game a bulk audit is to audit: its match and decks.</summary>
    public sealed record AuditTarget(string Match, string Mine, string Theirs);

    /// <summary>
    /// Starts a bulk audit (<c>playtest.py audit-run</c>): a run of kind "audit" whose games, each queued, are the
    /// <paramref name="targets"/>, audited <see cref="RunSettings.Parallel"/> at a time with the settings' auditor.
    /// </summary>
    public RunState StartAudit(IReadOnlyList<AuditTarget> targets, string auditor, string model, string effort, int parallel, RunStarter by)
    {
        var (python, runner, problem) = Runner();
        if (problem is not null)
            throw new InvalidOperationException(problem);
        if (targets.Count == 0)
            throw new ArgumentException("There are no games to audit.");
        if (parallel is < 1 or > 8)
            throw new ArgumentException("Parallel is 1 to 8.");
        if (string.IsNullOrWhiteSpace(auditor))
            throw new ArgumentException("Name the auditor's adapter.");
        Validate(auditor, model, effort);
        var id = $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-a{Guid.NewGuid().ToString("N")[..3]}";
        Directory.CreateDirectory(Folder);
        var log = Path.Combine(Folder, id + ".log");
        var settingsOf = new RunSettings(Games: targets.Count, Parallel: parallel, Player: null, PlayerEffort: null, Auditor: auditor, AuditorModel: NullIfBlank(model),
            AuditorEffort: NullIfBlank(effort), Resume: false);
        var games = targets.Select((x, i) => new RunGame(i + 1, x.Match, x.Mine, x.Theirs, "queued")).ToList();
        Write(new RunState(id, 0, SelfUrl, by, settingsOf, "running", DateTime.UtcNow, DateTime.UtcNow, Games: games,
            Events: [new RunEvent(DateTime.UtcNow, $"bulk audit of {targets.Count} game{(targets.Count == 1 ? "" : "s")} started by {Describe(by)}")], Log: log,
            Kind: RunState.AuditKind, Root: settings.PlaytestsFolder));
        var start = new ProcessStartInfo(python) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(runner)! };
        foreach (var arg in new[] { "-I", "-X", "utf8", runner, "audit-run", "--run-id", id, "--runs", Folder, "--root", settings.PlaytestsFolder, "--log", log, "--duel", SelfUrl ?? "http://localhost:5385" })
            start.ArgumentList.Add(arg);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("The runner didn't start.");
        lock (_lock)
        {
            if (Get(id) is { Pid: 0 } written)
                Write(written with { Pid = process.Id });
        }
        return Get(id);
    }

    static string NullIfBlank(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    static string Describe(RunStarter by) => by.Kind switch
    {
        "human" => "a person, from the dashboard",
        "orchestrator" => $"orchestrator {by.Name}",
        _ => by.Name ?? by.Kind,
    };

    /// <summary>
    /// Stops a run: "finish" lets it end the games it's playing and start no more; "now" ends its runner and every process
    /// under it, stops the matches it was playing and marks their games stopped.
    /// </summary>
    public RunState Stop(string id, bool now)
    {
        if (Get(id) is not { } run)
            return null;
        Directory.CreateDirectory(Folder);
        File.WriteAllText(StopPath(id), now ? "now" : "finish");
        if (!now)
            return run.IsLive ? Update(id, x => x with { Status = "stopping", Events = [.. x.Events, new RunEvent(DateTime.UtcNow, "asked to finish its games and stop")] }, onlyIfDead: false) : run;
        Kill(run);
        return Cleanup(id, "stopped", "stopped at once from the dashboard", onlyIfDead: false);
    }

    /// <summary>Every live run stopped now.</summary>
    public int StopAll()
    {
        var stopped = 0;
        foreach (var run in All().Where(x => x.IsLive || Alive(x)))
        {
            Stop(run.Id, now: true);
            stopped++;
        }
        return stopped;
    }

    static void Kill(RunState run)
    {
        if (!Alive(run))
            return;
        try
        {
            using var process = Process.GetProcessById(run.Pid);
            process.Kill(entireProcessTree: true);
            process.WaitForExit(10_000);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
        }
    }

    /// <summary>Rewrites a run's state when its runner can't be writing it (or when told to anyway, for a status the runner keeps).</summary>
    RunState Update(string id, Func<RunState, RunState> change, bool onlyIfDead)
    {
        lock (_lock)
        {
            if (Get(id) is not { } run || onlyIfDead && Alive(run))
                return Get(id);
            var changed = change(run);
            Write(changed);
            return changed;
        }
    }

    /// <summary>
    /// A run whose runner is gone: each game it was playing is marked <paramref name="phase"/> and its match stopped and
    /// put away (not resumed again), and the run gets that status.
    /// </summary>
    RunState Cleanup(string id, string phase, string why, bool onlyIfDead = true) => Update(id, run =>
    {
        var lost = 0;
        var games = run.Games.Select(game =>
        {
            if (!game.Pending)
                return game;
            lost++;
            // A bulk audit's matches were played already: kept, so they can still be audited.
            if (game.Match is { } match && !run.IsAudit)
                stopMatch(match);
            return game with { Phase = phase, FinishedUtc = DateTime.UtcNow, Error = why };
        }).ToList();
        return run with
        {
            Status = phase, FinishedUtc = DateTime.UtcNow, Games = games,
            Events = [.. run.Events, new RunEvent(DateTime.UtcNow, why + (lost > 0 ? $"; {lost} game{(lost == 1 ? "" : "s")} in flight {(lost == 1 ? "was" : "were")} {phase}" : ""))],
        };
    }, onlyIfDead);

    /// <summary>A playtest match ended and put away: its playtester stopped, the match closed and its saved record deleted.</summary>
    static void StopMatch(string matchId, MatchRegistry matches, PlaytestSessions sessions, Assistant.AssistantRegistry assistants)
    {
        try
        {
            if (matches.All.FirstOrDefault(x => x.Id == matchId) is { } match)
                foreach (var seat in match.PlaytestSeats.ToList())
                {
                    assistants.Existing(matchId, seat)?.Playtest("stop");
                    match.MarkPlaytested(seat, false);
                }
            sessions.Forget(matchId);
            matches.Discard(matchId);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or ArgumentException)
        {
        }
    }

    /// <summary>
    /// After the server starts (its matches resumed): each run that was live finds its runner alive (it outlived the restart
    /// and plays on, its matches resumed) or gone. A gone one loses the games it had in flight (their matches stopped); a
    /// run that asked to be resumed and still owes games is started again, anything else is marked interrupted.
    /// Returns what was done, a line a run.
    /// </summary>
    public IReadOnlyList<string> Recover()
    {
        var said = new List<string>();
        foreach (var run in All().Where(x => x.IsLive && Ours(x)))
        {
            if (Alive(run))
            {
                Update(run.Id, x => x with { Events = [.. x.Events, new RunEvent(DateTime.UtcNow, "the server restarted; the runner played on")] }, onlyIfDead: false);
                said.Add($"{run.Id}: its runner outlived the restart");
                continue;
            }
            // A bulk audit isn't resumed: the finished matches it audits aren't restored by a restart.
            var owes = !run.IsAudit && run.Status == "running" && run.Settings?.Resume != false && (run.Settings?.Games is 0 or null || run.Done < run.Settings.Games) && !File.Exists(StopPath(run.Id));
            if (owes)
            {
                Cleanup(run.Id, "interrupted", "the server restarted and the runner was gone");
                Update(run.Id, x => x with { Status = "running", FinishedUtc = null, Events = [.. x.Events, new RunEvent(DateTime.UtcNow, "resumed after the restart")] }, onlyIfDead: true);
                try
                {
                    Start(run.Settings, run.StartedBy, resumeId: run.Id);
                    said.Add($"{run.Id}: resumed");
                }
                catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception)
                {
                    Cleanup(run.Id, "interrupted", $"couldn't be resumed: {ex.Message}");
                    said.Add($"{run.Id}: interrupted ({ex.Message})");
                }
            }
            else
            {
                Cleanup(run.Id, "interrupted", "the server restarted and the runner was gone");
                said.Add($"{run.Id}: interrupted");
            }
        }
        return said;
    }

    /// <summary>A live run whose runner died while the server ran (a crash, killed by hand): its games cleaned up and the run marked failed.</summary>
    public void Sweep()
    {
        foreach (var run in All().Where(x => x.IsLive && Ours(x) && x.Pid > 0 && DateTime.UtcNow - x.UpdatedUtc > TimeSpan.FromSeconds(90)))
            if (!Alive(run))
                Cleanup(run.Id, run.Status == "stopping" ? "stopped" : "interrupted", "the runner ended without finishing (killed, or it crashed: see its log)");
    }

    /// <summary>
    /// A playtested match left playing by a run that has finished (its runner's stop came while the server was down or
    /// resuming): stopped and put away, as the run would have. Returns whether it was one.
    /// </summary>
    public bool StopOrphan(string matchId, string runId)
    {
        if (string.IsNullOrEmpty(runId) || Get(runId) is not { IsLive: false })
            return false;
        stopMatch(matchId);
        return true;
    }

    /// <summary>The last lines of a run's log.</summary>
    public string LogTail(string id, int lines = 200)
    {
        if (Get(id) is not { } run)
            return null;
        var path = run.Log ?? Path.Combine(Folder, id + ".log");
        if (!File.Exists(path))
            return "";
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var all = reader.ReadToEnd().Split('\n');
        return string.Join("\n", all.TakeLast(lines));
    }
}
