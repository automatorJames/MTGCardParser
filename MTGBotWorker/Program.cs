using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Hosting.WindowsServices;

// The bot worker: runs bot-training jobs (arena games, for now) for a coordinating ConsoleUtility on another machine.
// A job names a bundle (a build of ConsoleUtility with the files it reads, uploaded once and kept by its content hash)
// and a command line to run in it, so new bot code needs no reinstall here. Runs as a console app or as a Windows
// service (install-service.ps1). The protocol is in README.md.
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    // A Windows service starts in System32: settings are read from beside the exe.
    ContentRootPath = AppContext.BaseDirectory,
});
// The defaults are built into the exe, so an update (which replaces only the exe) brings any change to them. An
// appsettings.json beside it, left by an earlier install, is ignored; machine settings (key, port) are in settings.json.
var shipped = builder.Configuration.Sources.OfType<Microsoft.Extensions.Configuration.Json.JsonConfigurationSource>().FirstOrDefault(x => x.Path == "appsettings.json");
if (shipped is not null)
{
    var at = builder.Configuration.Sources.IndexOf(shipped);
    builder.Configuration.Sources.RemoveAt(at);
    builder.Configuration.Sources.Insert(at, new Microsoft.Extensions.Configuration.Json.JsonStreamConfigurationSource
    {
        Stream = typeof(WorkerSettings).Assembly.GetManifestResourceStream("MTGBotWorker.appsettings.json")!,
    });
}
builder.Configuration.AddJsonFile(Path.Combine(AppContext.BaseDirectory, "settings.json"), optional: true, reloadOnChange: false);
builder.Configuration.AddCommandLine(args);
builder.Host.UseWindowsService(o => o.ServiceName = "MTGBotWorker");
if (OperatingSystem.IsWindows())
    builder.Services.PostConfigure<Microsoft.Extensions.Logging.EventLog.EventLogSettings>(o => o.SourceName = "MTGBotWorker");
// Bundles are tens of megabytes.
builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = null);

var settings = builder.Configuration.GetSection("Worker").Get<WorkerSettings>() ?? new WorkerSettings();
var dataDir = string.IsNullOrWhiteSpace(settings.DataDir) ? Path.Combine(AppContext.BaseDirectory, "data") : settings.DataDir;
var bundlesDir = Path.Combine(dataDir, "bundles");
var jobsDir = Path.Combine(dataDir, "jobs");
Directory.CreateDirectory(bundlesDir);
Directory.CreateDirectory(jobsDir);

var app = builder.Build();
var log = app.Logger;
var jobs = new ConcurrentDictionary<string, Job>();
var version = Version();
log.LogInformation("MTG bot worker {Version}: {Jobs} job(s) at once, data in {DataDir}{Auth}", version, settings.Jobs, dataDir,
    string.IsNullOrWhiteSpace(settings.ApiKey) ? ", no API key (anyone who can reach it can run anything as it)" : "");

app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api") && !string.IsNullOrWhiteSpace(settings.ApiKey)
        && context.Request.Headers.Authorization.ToString() != $"Bearer {settings.ApiKey.Trim()}")
    {
        context.Response.StatusCode = 401;
        await context.Response.WriteAsJsonAsync(new { error = "This worker needs its API key." });
        return;
    }
    try
    {
        await next();
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
        log.LogError(ex, "{Path}", context.Request.Path);
        if (!context.Response.HasStarted)
        {
            context.Response.StatusCode = 500;
            await context.Response.WriteAsJsonAsync(new { error = ex.Message });
        }
    }
});

app.MapGet("/", () => $"MTG bot worker {version}. See README.md.");

app.MapGet("/api/health", () => Results.Json(new
{
    version,
    machine = Environment.MachineName,
    cores = Environment.ProcessorCount,
    slots = settings.Jobs,
    running = jobs.Values.Count(x => x.State == "running"),
    started = Process.GetCurrentProcess().StartTime.ToUniversalTime(),
    bundles = Directory.GetDirectories(bundlesDir).Length,
}));

app.MapGet("/api/bundles/{hash}", (string hash) =>
    !ValidHash(hash) ? Results.BadRequest() : File.Exists(Path.Combine(bundlesDir, hash, ".complete")) ? Results.NoContent() : Results.NotFound());

// The bundle as a zip. Unpacked beside its final folder and moved in whole, so a job never sees half of one.
app.MapPut("/api/bundles/{hash}", async (string hash, HttpRequest request, CancellationToken ct) =>
{
    if (!ValidHash(hash))
        return Results.BadRequest(new { error = "A bundle's name is its hash: 16 to 64 hex digits." });
    var final = Path.Combine(bundlesDir, hash);
    if (File.Exists(Path.Combine(final, ".complete")))
        return Results.NoContent();
    var temp = Path.Combine(bundlesDir, $".{hash}.{Guid.NewGuid():N}");
    var zip = temp + ".zip";
    await using (var file = File.Create(zip))
        await request.Body.CopyToAsync(file, ct);
    ZipFile.ExtractToDirectory(zip, temp);
    File.Delete(zip);
    File.WriteAllText(Path.Combine(temp, ".complete"), DateTime.UtcNow.ToString("O"));
    try
    {
        if (Directory.Exists(final))
            Directory.Delete(final, recursive: true);
        Directory.Move(temp, final);
    }
    catch (IOException) when (File.Exists(Path.Combine(final, ".complete")))
    {
        // Another upload of the same bundle got there first.
        Directory.Delete(temp, recursive: true);
    }
    log.LogInformation("Bundle {Hash} unpacked", hash);
    return Results.NoContent();
});

app.MapPost("/api/jobs", (JobRequest job) =>
{
    if (!ValidHash(job.Bundle) || !File.Exists(Path.Combine(bundlesDir, job.Bundle, ".complete")))
        return Results.NotFound(new { error = $"No bundle {job.Bundle}: upload it first." });
    var root = Path.GetFullPath(Path.Combine(bundlesDir, job.Bundle));
    var exe = Path.GetFullPath(Path.Combine(root, job.Exe));
    if (!exe.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !File.Exists(exe))
        return Results.BadRequest(new { error = $"No {job.Exe} in the bundle." });
    lock (jobs)
    {
        if (jobs.Values.Count(x => x.State == "running") >= settings.Jobs)
            return Results.Conflict(new { error = "Busy: every slot is running a job." });
        var id = Guid.NewGuid().ToString("N")[..12];
        var started = Job.Start(id, exe, root, job, Path.Combine(jobsDir, id + ".out"), settings.LowPriority, log);
        jobs[id] = started;
        File.WriteAllText(Path.Combine(root, ".used"), DateTime.UtcNow.ToString("O"));
        log.LogInformation("Job {Id}: {Exe} {Args}", id, job.Exe, string.Join(' ', job.Args));
        return Results.Json(new { id }, statusCode: 202);
    }
});

// Every job this worker knows (finished ones are forgotten after a day), latest first: what it's doing, for the monitor.
app.MapGet("/api/jobs", () => Results.Json(jobs.Values.OrderByDescending(x => x.Started).Select(x => new
{
    id = x.Id,
    state = x.State,
    started = x.Started,
    finished = x.Finished == DateTime.MaxValue ? (DateTime?)null : x.Finished,
    exitCode = x.ExitCode,
    bundle = x.Bundle,
    args = x.Args,
})));

// The job's state and its output from a character offset, so a coordinator can read results as they come.
app.MapGet("/api/jobs/{id}", (string id, long? from) =>
{
    if (!jobs.TryGetValue(id, out var job))
        return Results.NotFound(new { error = "No such job." });
    var (output, next) = job.Output(from ?? 0);
    return Results.Json(new { state = job.State, exitCode = job.ExitCode, output, next, error = job.ErrorTail() });
});

app.MapDelete("/api/jobs/{id}", (string id) =>
{
    if (!jobs.TryGetValue(id, out var job))
        return Results.NotFound(new { error = "No such job." });
    job.Kill();
    return Results.NoContent();
});

app.MapPost("/api/admin/update", (HttpRequest request, CancellationToken ct) => SelfUpdate(request, ct));

// Housekeeping: finished jobs go after a day, bundles no job has used for KeepBundlesDays.
_ = Task.Run(async () =>
{
    while (true)
    {
        await Task.Delay(TimeSpan.FromHours(1));
        try
        {
            foreach (var (id, job) in jobs)
                if (job.State != "running" && job.Finished < DateTime.UtcNow.AddDays(-1) && jobs.TryRemove(id, out _))
                    File.Delete(job.OutputPath);
            var inUse = jobs.Values.Where(x => x.State == "running").Select(x => x.Root).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var dir in Directory.GetDirectories(bundlesDir))
            {
                var used = Path.Combine(dir, ".used");
                var last = File.Exists(used) ? File.GetLastWriteTimeUtc(used) : Directory.GetLastWriteTimeUtc(dir);
                if (!inUse.Contains(Path.GetFullPath(dir)) && last < DateTime.UtcNow.AddDays(-settings.KeepBundlesDays))
                    Directory.Delete(dir, recursive: true);
            }
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Housekeeping");
        }
    }
});

app.Run();

static bool ValidHash(string? hash) => hash is not null && Regex.IsMatch(hash, "^[0-9a-f]{16,64}$");

static string? Version()
{
    try
    {
        using var file = File.OpenRead(Environment.ProcessPath!);
        return Convert.ToHexStringLower(SHA256.HashData(file))[..12];
    }
    catch (Exception)
    {
        return null;
    }
}

// A new worker exe pushed over HTTP (deploy-worker.ps1) takes the running one's place, and the process ends abruptly so
// the service's recovery settings start it again from the new file; the previous exe stays beside it as .old.
async Task<IResult> SelfUpdate(HttpRequest request, CancellationToken ct)
{
    if (string.IsNullOrWhiteSpace(settings.ApiKey))
        return Results.Json(new { error = "This worker has no API key, so it doesn't take updates." }, statusCode: 403);
    if (!WindowsServiceHelpers.IsWindowsService() || Environment.ProcessPath is not { } exe)
        return Results.Json(new { error = "Only the installed service updates itself: it relies on the service starting it again." }, statusCode: 409);
    var incoming = exe + ".new";
    await using (var file = File.Create(incoming))
        await request.Body.CopyToAsync(file, ct);
    var header = new byte[2];
    await using (var file = File.OpenRead(incoming))
        await file.ReadExactlyAsync(header, ct);
    if (header is not [(byte)'M', (byte)'Z'] || new FileInfo(incoming).Length < 1024 * 1024)
    {
        File.Delete(incoming);
        return Results.BadRequest(new { error = "That isn't a worker exe." });
    }
    foreach (var job in jobs.Values)
        job.Kill();
    var old = exe + ".old";
    File.Delete(old);
    File.Move(exe, old);
    File.Move(incoming, exe);
    log.LogWarning("Updated from {Version}; restarting on the new build", version);
    _ = Task.Run(async () =>
    {
        await Task.Delay(TimeSpan.FromSeconds(1));
        Environment.FailFast("MTG bot worker: restarting to run an update.");
    });
    return Results.Json(new { restarting = true }, statusCode: 202);
}

sealed class WorkerSettings
{
    public string ApiKey { get; set; } = "";
    public string DataDir { get; set; } = "";
    /// <summary>
    /// Jobs run at once. An arena runs two on each machine (two lanes, each playing half its games), so one lane's batch
    /// tail doesn't leave cores idle. (Installs before this wrote "Slots": 1 into settings.json; that name is now ignored.)
    /// </summary>
    public int Jobs { get; set; } = 2;
    /// <summary>
    /// Run jobs below normal priority. Off by default: on Windows 11, a below-normal process is scheduled as background
    /// work, and on a CPU with performance and efficiency cores it got about a quarter of the cores a normal one did
    /// (3.4 against 12.1). Normal priority still yields to whatever is in the foreground. (Installs before this wrote
    /// "BelowNormalPriority": true into settings.json; that name is now ignored.)
    /// </summary>
    public bool LowPriority { get; set; }
    public int KeepBundlesDays { get; set; } = 7;
}

/// <param name="Bundle">The bundle's hash.</param>
/// <param name="Exe">The program to run, relative to the bundle ("app/ConsoleUtility.exe").</param>
/// <param name="Args">Its arguments; it runs in the bundle's folder, so paths in them may be relative to it.</param>
/// <param name="Env">Environment variables to set for it.</param>
sealed record JobRequest(string Bundle, string Exe, string[] Args, Dictionary<string, string>? Env);

sealed class Job
{
    readonly Process _process;
    readonly LinkedList<string> _errors = new();
    readonly object _lock = new();

    Job(string id, string root, string outputPath, Process process)
    {
        Id = id;
        Root = root;
        OutputPath = outputPath;
        _process = process;
    }

    public string Id { get; }
    public string Root { get; }
    public string OutputPath { get; }
    public string State { get; private set; } = "running";
    public int? ExitCode { get; private set; }
    public DateTime Finished { get; private set; } = DateTime.MaxValue;
    public DateTime Started { get; } = DateTime.UtcNow;
    public string? Bundle { get; private set; }
    public IReadOnlyList<string> Args { get; private set; } = [];

    public static Job Start(string id, string exe, string root, JobRequest request, string outputPath, bool belowNormal, ILogger log)
    {
        var info = new ProcessStartInfo(exe)
        {
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var arg in request.Args)
            info.ArgumentList.Add(arg);
        foreach (var (key, value) in request.Env ?? [])
            info.Environment[key] = value;
        var process = new Process { StartInfo = info, EnableRaisingEvents = true };
        var job = new Job(id, root, outputPath, process) { Bundle = request.Bundle, Args = request.Args };
        var output = new StreamWriter(new FileStream(outputPath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete)) { AutoFlush = true };
        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null)
                return;
            lock (job._lock)
                output.WriteLine(e.Data);
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null)
                return;
            lock (job._lock)
            {
                job._errors.AddLast(e.Data);
                if (job._errors.Count > 100)
                    job._errors.RemoveFirst();
            }
        };
        process.Exited += (_, _) =>
        {
            // The output's last lines arrive after Exited: wait for the stream to close.
            process.WaitForExit();
            lock (job._lock)
            {
                output.Dispose();
                job.ExitCode = process.ExitCode;
                job.State = job.State == "killed" ? "killed" : process.ExitCode == 0 ? "done" : "failed";
                job.Finished = DateTime.UtcNow;
            }
            log.LogInformation("Job {Id} {State} ({ExitCode})", id, job.State, process.ExitCode);
        };
        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        if (belowNormal)
        {
            try { process.PriorityClass = ProcessPriorityClass.BelowNormal; }
            catch (Exception) { }
        }
        return job;
    }

    /// <summary>The output from character <paramref name="from"/> on, and where the next read starts.</summary>
    public (string Text, long Next) Output(long from)
    {
        lock (_lock)
        {
            using var stream = new FileStream(OutputPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (from >= stream.Length)
                return ("", stream.Length);
            stream.Seek(from, SeekOrigin.Begin);
            using var reader = new StreamReader(stream);
            var text = reader.ReadToEnd();
            // Only whole lines, so a reader never sees half of one.
            var end = text.LastIndexOf('\n') + 1;
            return (text[..end], from + System.Text.Encoding.UTF8.GetByteCount(text.AsSpan(0, end)));
        }
    }

    public string ErrorTail()
    {
        lock (_lock)
            return string.Join('\n', _errors.TakeLast(20));
    }

    public void Kill()
    {
        lock (_lock)
        {
            if (State != "running")
                return;
            State = "killed";
        }
        try { _process.Kill(entireProcessTree: true); }
        catch (Exception) { }
    }
}
