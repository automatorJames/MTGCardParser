using System.Collections.Immutable;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ArenaMonitor.Services;

/// <summary>A finished game, from A's side: its outcome, the decks, and where it was played.</summary>
public sealed record GameRecord(int Game, string Outcome, int Turn, int Searched, double Seconds, int Rollouts, string? Error, double Wall,
    string Machine, string Deck, string OpponentDeck, bool First, double T, DateTime At)
{
    /// <summary>A's points: a win 1, a draw a half, a loss 0; null if the game threw.</summary>
    public double? Points => Outcome switch { "won" => 1, "drew" => 0.5, "lost" => 0, _ => null };
}

/// <summary>Something a worker did or had happen in a run: joined, sent a batch, failed, was updated.</summary>
public sealed record WorkerNote(string Machine, string Kind, string Text, double T, DateTime At, string? Job, ImmutableArray<int> Games);

public enum RunStatus { Running, Finished, StoppedEarly, Ended }

/// <summary>
/// One run's record (ConsoleUtility's RunLog): run.json read once, events.jsonl read on from where it was last read.
/// Lists are replaced, not changed, so a page reading them while they grow sees a consistent copy.
/// </summary>
public sealed class RunState
{
    public string Id { get; }
    public string Folder { get; }
    public JsonObject Setup { get; }
    public string Kind => Text("kind") ?? "?";
    public DateTime Started => Setup["started"]?.GetValue<DateTime>() ?? DateTime.MinValue;
    public string Machine => Text("machine") ?? "?";
    public int Pid => Setup["pid"]?.GetValue<int>() ?? 0;
    public string A => Text("a") ?? "";
    public string B => Text("b") ?? "";
    public int TotalGames => Setup["games"]?.GetValue<int>() ?? 0;

    /// <summary>
    /// Why the run was started: what it's meant to show. A <c>why.txt</c> in the run's folder (written any time, so a run
    /// already going or finished can be given one) wins over the <c>why=</c> setting it started with.
    /// </summary>
    public string? Why => _whyNote ?? Text("why");
    string? _whyNote;
    DateTime _whyWritten;

    public ImmutableList<GameRecord> Games { get; private set; } = [];
    public ImmutableList<WorkerNote> Notes { get; private set; } = [];
    public JsonObject? End { get; private set; }
    public JsonObject? Stopped { get; private set; }
    /// <summary>evalcheck: games finished, and decided (won by someone).</summary>
    public (int Done, int Decided) Progress { get; private set; }
    /// <summary>evalcheck: when each game finished, and where (a fit spread over the pool names the box; one played alone, its own machine).</summary>
    public ImmutableList<(DateTime At, string Machine)> FitGames { get; private set; } = [];
    public DateTime LastEvent { get; private set; }

    long _offset;
    readonly Lock _lock = new();

    RunState(string id, string folder, JsonObject setup) => (Id, Folder, Setup, LastEvent) = (id, folder, setup, setup["started"]?.GetValue<DateTime>() ?? DateTime.MinValue);

    public string? Text(string key) => Setup[key] is JsonValue value && value.TryGetValue<string>(out var text) ? text : Setup[key]?.ToJsonString();

    public static RunState? Load(string folder)
    {
        try
        {
            var setup = JsonNode.Parse(File.ReadAllText(Path.Combine(folder, "run.json")))?.AsObject();
            return setup is null ? null : new RunState(Path.GetFileName(folder), folder, setup);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Reads the events written since the last read, and the why.txt note if it changed.</summary>
    public void Refresh()
    {
        RefreshWhy();
        var path = Path.Combine(Folder, "events.jsonl");
        lock (_lock)
        {
            try
            {
                var info = new FileInfo(path);
                if (!info.Exists || info.Length <= _offset)
                    return;
                using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                file.Seek(_offset, SeekOrigin.Begin);
                var bytes = new byte[info.Length - _offset];
                var read = file.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false);
                // Only whole lines: a line being written is read next time.
                var end = Array.LastIndexOf(bytes, (byte)'\n', read - 1);
                if (end < 0)
                    return;
                var games = Games.ToBuilder();
                var notes = Notes.ToBuilder();
                var fit = FitGames.ToBuilder();
                foreach (var line in Encoding.UTF8.GetString(bytes, 0, end + 1).Split('\n', StringSplitOptions.RemoveEmptyEntries))
                    Apply(line, games, notes, fit);
                (Games, Notes, FitGames) = (games.ToImmutable(), notes.ToImmutable(), fit.ToImmutable());
                _offset += end + 1;
            }
            catch (IOException)
            {
                // Being written or moved: next time.
            }
        }
    }

    void RefreshWhy()
    {
        try
        {
            var note = new FileInfo(Path.Combine(Folder, "why.txt"));
            if (!note.Exists)
                (_whyNote, _whyWritten) = (null, default);
            else if (note.LastWriteTimeUtc != _whyWritten)
                (_whyNote, _whyWritten) = (File.ReadAllText(note.FullName).Trim() is { Length: > 0 } text ? text : null, note.LastWriteTimeUtc);
        }
        catch (IOException)
        {
            // Being written: next time.
        }
    }

    void Apply(string line, ImmutableList<GameRecord>.Builder games, ImmutableList<WorkerNote>.Builder notes, ImmutableList<(DateTime At, string Machine)>.Builder fit)
    {
        JsonObject e;
        try
        {
            e = JsonNode.Parse(line)!.AsObject();
        }
        catch (JsonException)
        {
            return;
        }
        string S(string key) => e[key] is JsonValue v && v.TryGetValue<string>(out var s) ? s : "";
        int I(string key) => e[key] is JsonValue v && v.TryGetValue<int>(out var i) ? i : 0;
        double D(string key) => e[key] is JsonValue v && v.TryGetValue<double>(out var d) ? d : 0;
        var at = e["at"]?.GetValue<DateTime>() ?? DateTime.UtcNow;
        var t = D("t");
        LastEvent = at;
        switch (S("type"))
        {
            case "game":
                games.Add(new GameRecord(I("game"), S("outcome"), I("turn"), I("searched"), D("seconds"), I("rollouts"), e["error"] is null ? null : S("error"),
                    D("wall"), S("machine"), S("deck"), S("opponentDeck"), e["first"]?.GetValue<bool>() ?? false, t, at));
                break;
            case "worker":
                notes.Add(new WorkerNote(S("machine"), S("kind"), S("text"), t, at, e["job"] is null ? null : S("job"),
                    e["games"] is JsonArray list ? [.. list.Select(x => x!.GetValue<int>())] : []));
                break;
            case "progress":
                Progress = (I("done"), I("decided"));
                fit.Add((at, S("machine") is { Length: > 0 } box ? box : Machine));
                break;
            case "stopped":
                Stopped = e;
                break;
            case "end":
                End = e;
                break;
        }
    }

    /// <summary>Still going: its process is alive (on this machine), or it wrote something in the last ten minutes (elsewhere).</summary>
    public RunStatus Status
    {
        get
        {
            if (End is { } end)
                return end["stoppedEarly"]?.GetValue<bool>() == true ? RunStatus.StoppedEarly : RunStatus.Finished;
            if (!string.Equals(Machine, Environment.MachineName, StringComparison.OrdinalIgnoreCase))
                return DateTime.UtcNow - LastEvent < TimeSpan.FromMinutes(10) ? RunStatus.Running : RunStatus.Ended;
            try
            {
                using var process = Process.GetProcessById(Pid);
                var started = Setup["processStarted"]?.GetValue<DateTime>();
                return started is null || Math.Abs((process.StartTime.ToUniversalTime() - started.Value).TotalSeconds) < 2 ? RunStatus.Running : RunStatus.Ended;
            }
            catch (Exception)
            {
                return RunStatus.Ended;
            }
        }
    }

    /// <summary>
    /// The batches a box played for this run, as jobs: from its batch events, ended by its batch-done event (or killed,
    /// if the run ended first). This machine's box has no worker API to ask, so its jobs are read from here.
    /// </summary>
    public IEnumerable<WorkerJob> JobsOn(string machine)
    {
        var notes = Notes;
        foreach (var batch in notes.Where(x => x.Kind == "batch" && x.Machine.Equals(machine, StringComparison.OrdinalIgnoreCase) && x.Job is not null))
        {
            var done = notes.FirstOrDefault(x => x.Kind == "batch-done" && x.Job == batch.Job);
            var state = done is not null ? (done.Text.Contains("elsewhere first") ? "killed" : "done")
                : Status == RunStatus.Running ? "running" : "killed";
            var parallel = System.Text.RegularExpressions.Regex.Match(batch.Text, @"(\d+) at once") is { Success: true } m ? m.Groups[1].Value : "";
            yield return new WorkerJob(batch.Job!, state, batch.At, done?.At, null, null,
                [$"a={A}", $"b={B}", $"games={Ranges(batch.Games)}", $"parallel={parallel}"]);
        }
    }

    /// <summary>Game numbers as runs of ranges, as the arena writes them: 0-7,12.</summary>
    static string Ranges(IEnumerable<int> games)
    {
        var parts = new List<string>();
        foreach (var g in games.Order())
            if (parts.Count > 0 && parts[^1].Split('-') is var last && int.Parse(last[^1]) == g - 1)
                parts[^1] = $"{last[0]}-{g}";
            else
                parts.Add(g.ToString());
        return string.Join(",", parts);
    }

    public TimeSpan Elapsed => (End?["at"]?.GetValue<DateTime>() ?? (Status == RunStatus.Running ? DateTime.UtcNow : LastEvent)) - Started;
}
