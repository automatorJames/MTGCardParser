using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ConsoleUtility;

/// <summary>
/// What a training run (an arena or an evalcheck) is doing, for ArenaMonitor to show. Each run has a folder under
/// <c>%LocalAppData%\MTGBotWorker\runs</c>, named by when and where it started. It holds <c>run.json</c>, how the run is
/// set up, written once at the start, and <c>events.jsonl</c>, one JSON object a line, as things happen: games
/// finished, batches handed to workers, workers updated or failing, an early stop, the end. Each event has <c>type</c>,
/// <c>at</c> (UTC) and <c>t</c> (seconds since the start).
/// </summary>
sealed class RunLog
{
    public static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MTGBotWorker", "runs");
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = false };

    /// <summary>This process's run, if it records one.</summary>
    public static RunLog Current { get; private set; }

    public string Id { get; }
    readonly StreamWriter _events;
    readonly Stopwatch _clock = Stopwatch.StartNew();

    RunLog(string id, StreamWriter events) => (Id, _events) = (id, events);

    /// <summary>Starts this process's run: <paramref name="setup"/> (an object of its settings) goes into run.json with what every run has.</summary>
    public static RunLog Start(string kind, object setup)
    {
        try
        {
            var started = DateTime.UtcNow;
            var process = Process.GetCurrentProcess();
            var id = $"{started:yyyyMMdd-HHmmss}-{kind}-{Environment.MachineName}-{process.Id}";
            var folder = Path.Combine(Root, id);
            Directory.CreateDirectory(folder);
            var run = JsonSerializer.SerializeToNode(setup, Json)!.AsObject();
            run["id"] = id;
            run["kind"] = kind;
            run["started"] = started;
            run["machine"] = Environment.MachineName;
            run["pid"] = process.Id;
            // With the pid, says whether the run is still going: pids are reused.
            run["processStarted"] = process.StartTime.ToUniversalTime();
            run["workingDirectory"] = Directory.GetCurrentDirectory();
            run["commandLine"] = new JsonArray([.. Environment.GetCommandLineArgs().Skip(1).Select(x => (JsonNode)x)]);
            run["commit"] = Commit();
            File.WriteAllText(Path.Combine(folder, "run.json"), run.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            var events = new StreamWriter(new FileStream(Path.Combine(folder, "events.jsonl"), FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete)) { AutoFlush = true };
            return Current = new RunLog(id, events);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Not recording this run for the monitor: {ex.Message}");
            return null;
        }
    }

    /// <summary>An event: <paramref name="data"/>'s properties, with its type and time.</summary>
    public void Event(string type, object data = null)
    {
        var line = (data is null ? new JsonObject() : JsonSerializer.SerializeToNode(data, Json)!.AsObject());
        line.Insert(0, "type", type);
        line.Insert(1, "at", DateTime.UtcNow);
        line.Insert(2, "t", Math.Round(_clock.Elapsed.TotalSeconds, 1));
        var text = line.ToJsonString(Json);
        lock (_events)
            _events.WriteLine(text);
    }

    /// <summary>The repository's commit, if the run is in one (the arena runs from the repository).</summary>
    static string Commit()
    {
        try
        {
            var start = new ProcessStartInfo("git", "rev-parse --short HEAD") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            using var git = Process.Start(start)!;
            var output = git.StandardOutput.ReadToEnd().Trim();
            git.WaitForExit(5000);
            return git.ExitCode == 0 ? output : null;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
