using System.Collections.Immutable;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

namespace ArenaMonitor.Services;

/// <summary>A job a worker has run or is running.</summary>
public sealed record WorkerJob(string Id, string State, DateTime Started, DateTime? Finished, int? ExitCode, string? Bundle, IReadOnlyList<string> Args)
{
    /// <summary>The setting=value arguments, by name (an arena's a, b, games, parallel...).</summary>
    public string? Arg(string name) => Args.FirstOrDefault(x => x.StartsWith(name + "=", StringComparison.Ordinal))?[(name.Length + 1)..];
}

/// <summary>
/// A box in the pool: what a worker said when last asked (or why it didn't answer), or this machine, from its runs.
/// AtOnce is how many games it plays at once.
/// </summary>
public sealed record MachineStatus(string Name, bool Reachable, string? Error, string? Version, int Cores, int Slots, int Running, int Bundles,
    DateTime? Started, ImmutableList<WorkerJob> Jobs, DateTime Checked, DateTime? LastSeen, bool Local = false, int AtOnce = 0);

/// <summary>
/// Every box in the pool, every five seconds: this machine (the arena's own box, read from its runs) and each worker in
/// keys.json (asked for its build, cores and jobs). The file is read each time, so a newly installed machine shows up on
/// its own.
/// </summary>
public sealed class WorkerMonitor(MonitorPaths paths, RunStore runs, ILogger<WorkerMonitor> log) : BackgroundService
{
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(4) };
    (DateTime Written, string? Version) _current;

    public ImmutableDictionary<string, MachineStatus> Machines { get; private set; } = ImmutableDictionary<string, MachineStatus>.Empty.WithComparers(StringComparer.OrdinalIgnoreCase);

    /// <summary>The worker build the arena rolls out (ConsoleUtility publishes it when the worker's sources change), by the same version the workers report.</summary>
    public string? CurrentBuild
    {
        get
        {
            try
            {
                var info = new FileInfo(paths.CurrentWorker);
                if (!info.Exists)
                    return null;
                if (_current.Written != info.LastWriteTimeUtc)
                {
                    using var file = File.OpenRead(info.FullName);
                    _current = (info.LastWriteTimeUtc, Convert.ToHexStringLower(SHA256.HashData(file))[..12]);
                }
                return _current.Version;
            }
            catch (IOException)
            {
                return _current.Version;
            }
        }
    }

    public event Action? Changed;

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                var keys = ReadKeys();
                var checks = await Task.WhenAll(keys.Select(x => Check(x.Key, x.Value, stop)));
                Machines = checks.Append(Here()).ToImmutableDictionary(x => x.Name, StringComparer.OrdinalIgnoreCase);
                Changed?.Invoke();
            }
            catch (Exception ex) when (!stop.IsCancellationRequested)
            {
                log.LogWarning(ex, "Checking the workers failed");
            }
            try { await Task.Delay(TimeSpan.FromSeconds(5), stop); }
            catch (OperationCanceledException) { }
        }
    }

    /// <summary>
    /// This machine as a box: its jobs are the batches its runs record for it; it's playing while one of them is, or while a
    /// run without workers plays here in-process.
    /// </summary>
    MachineStatus Here()
    {
        var me = Environment.MachineName;
        var recent = runs.All().Where(x => x.Machine.Equals(me, StringComparison.OrdinalIgnoreCase)).Take(30).ToList();
        var going = recent.Where(x => x.Status == RunStatus.Running).ToList();
        var jobs = recent.SelectMany(x => x.JobsOn(me)).OrderByDescending(x => x.Started).Take(25).ToImmutableList();
        // A fit, or an arena without workers, plays here in-process.
        var inProcess = going.Count(x => x.Kind == "evalcheck" || x.Kind == "arena" && x.Text("workers") is "0" or null && x.Text("parallel") != "0");
        var parallel = going.Select(x => int.TryParse(x.Text("parallel"), out var p) ? p : 0).FirstOrDefault(p => p > 0);
        return new MachineStatus(me, true, null, null, Environment.ProcessorCount, 1, jobs.Count(x => x.State == "running") + inProcess, 0,
            null, jobs, DateTime.UtcNow, DateTime.UtcNow,
            Local: true, AtOnce: parallel > 0 ? parallel : Math.Max(1, Environment.ProcessorCount / 2));
    }

    Dictionary<string, string> ReadKeys()
    {
        try
        {
            if (!File.Exists(paths.Keys))
                return [];
            var keys = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(paths.Keys)) ?? [];
            // The coordinator plays through its own threads, not its worker.
            return keys.Where(x => !x.Key.Equals(Environment.MachineName, StringComparison.OrdinalIgnoreCase)).ToDictionary();
        }
        catch (Exception ex)
        {
            log.LogWarning("Reading {Keys}: {Message}", paths.Keys, ex.Message);
            return [];
        }
    }

    async Task<MachineStatus> Check(string machine, string key, CancellationToken stop)
    {
        var lastSeen = Machines.GetValueOrDefault(machine)?.LastSeen;
        try
        {
            var health = await Get(machine, key, "api/health", stop);
            var jobs = await Get(machine, key, "api/jobs", stop);
            var list = jobs.ValueKind == JsonValueKind.Array
                ? jobs.EnumerateArray().Select(x => new WorkerJob(
                    x.GetProperty("id").GetString()!, x.GetProperty("state").GetString()!, x.GetProperty("started").GetDateTime(),
                    x.GetProperty("finished").ValueKind == JsonValueKind.Null ? null : x.GetProperty("finished").GetDateTime(),
                    x.GetProperty("exitCode").ValueKind == JsonValueKind.Null ? null : x.GetProperty("exitCode").GetInt32(),
                    x.GetProperty("bundle").GetString(), [.. x.GetProperty("args").EnumerateArray().Select(a => a.GetString()!)])).ToImmutableList()
                : [];
            int Number(string name) => health.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : 0;
            return new MachineStatus(machine, true, null, health.GetProperty("version").GetString(), Number("cores"), Number("slots"), Number("running"), Number("bundles"),
                health.TryGetProperty("started", out var started) && started.ValueKind == JsonValueKind.String ? started.GetDateTime() : null,
                list, DateTime.UtcNow, DateTime.UtcNow, AtOnce: Math.Max(1, Number("cores") / 2));
        }
        catch (Exception ex) when (!stop.IsCancellationRequested)
        {
            var error = ex is TaskCanceledException ? "no answer within 4 s" : ex.InnerException?.Message ?? ex.Message;
            return new MachineStatus(machine, false, error, null, 0, 0, 0, 0, null, [], DateTime.UtcNow, lastSeen);
        }
    }

    async Task<JsonElement> Get(string machine, string key, string path, CancellationToken stop)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"http://{machine}:8677/{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        using var response = await _http.SendAsync(request, stop);
        // A worker from before /api/jobs answers 404 there: no jobs to show.
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound && path == "api/jobs")
            return default;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>(Json, stop);
    }
}
