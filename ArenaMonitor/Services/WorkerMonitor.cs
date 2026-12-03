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

/// <summary>What a worker said when last asked, or why it didn't answer.</summary>
public sealed record MachineStatus(string Name, bool Reachable, string? Error, string? Version, int Cores, int Slots, int Running, int Bundles,
    DateTime? Started, ImmutableList<WorkerJob> Jobs, DateTime Checked, DateTime? LastSeen);

/// <summary>
/// Asks every worker in keys.json how it is every five seconds (its build, cores, jobs), so pages show the latest without
/// waiting. The file is read each time, so a newly installed machine shows up on its own.
/// </summary>
public sealed class WorkerMonitor(MonitorPaths paths, ILogger<WorkerMonitor> log) : BackgroundService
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
                Machines = checks.ToImmutableDictionary(x => x.Name, StringComparer.OrdinalIgnoreCase);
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
                list, DateTime.UtcNow, DateTime.UtcNow);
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
