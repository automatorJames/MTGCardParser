using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ConsoleUtility;

/// <summary>
/// Plays an arena's games on the bot workers (<c>MTGBotWorker</c>, a Windows service on other machines) as well as this
/// machine. The workers are the machines in <c>%LocalAppData%\MTGBotWorker\keys.json</c> (<c>workers=1</c>, which
/// deploy-worker.ps1 -Package fills) or in another file of the same shape (<c>workers=path</c>): machine name to API key.
/// <para>
/// This build of ConsoleUtility, the rules file, the decks and any evaluation weights the agents read go to each worker
/// once as a bundle named by its content's hash. Each worker then takes batches of games from the same queue as this
/// machine's threads, runs them as <c>arena ... games=…</c> in the bundle, and reports each game as it finishes, so
/// <c>stop=1</c> sees every machine's games. A worker that fails or stops answering has its batch put back for the
/// others.
/// </para>
/// <para>
/// The workers are kept on the current worker build: when the MTGBotWorker project's sources have changed, the arena
/// publishes it again (into <c>%LocalAppData%\MTGBotWorker\current</c>), and pushes that build to each worker running
/// another, once the worker is idle (an update kills its jobs, which may be another arena's).
/// </para>
/// </summary>
static class ArenaWorkers
{
    const int Port = 8677;
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>"0-7,12" as 0 to 7 and 12.</summary>
    public static IEnumerable<int> ParseGames(string text)
    {
        foreach (var part in text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var dash = part.IndexOf('-');
            if (dash < 0)
                yield return int.Parse(part);
            else
                for (int g = int.Parse(part[..dash]), last = int.Parse(part[(dash + 1)..]); g <= last; g++)
                    yield return g;
        }
    }

    static string FormatGames(IEnumerable<int> unordered)
    {
        var games = unordered.Order().ToList();
        var parts = new List<string>();
        for (var i = 0; i < games.Count;)
        {
            var j = i;
            while (j + 1 < games.Count && games[j + 1] == games[j] + 1)
                j++;
            parts.Add(i == j ? $"{games[i]}" : $"{games[i]}-{games[j]}");
            i = j + 1;
        }
        return string.Join(',', parts);
    }

    public static string Line(GameResult result) => "GAME " + JsonSerializer.Serialize(result, Json);

    /// <summary>
    /// The games not yet started, lowest first, and those being played. A game's first result is the one that counts. Once
    /// none are left to start, a worker with nothing to do plays a game already being played elsewhere (one copy more at
    /// most, the longest-running first), so a slow machine's last batch doesn't hold up the end of the run.
    /// </summary>
    public sealed class GameQueue(int games)
    {
        readonly SortedSet<int> _left = [.. Enumerable.Range(0, games)];
        readonly Dictionary<int, int> _copies = [];
        readonly Dictionary<int, long> _started = [];
        readonly HashSet<int> _done = [];

        void Start(int game)
        {
            _copies[game] = _copies.GetValueOrDefault(game) + 1;
            _started.TryAdd(game, Environment.TickCount64);
        }

        public bool TryTake(out int game)
        {
            lock (_left)
            {
                game = _left.Count > 0 ? _left.Min : -1;
                if (game < 0 || !_left.Remove(game))
                    return false;
                Start(game);
                return true;
            }
        }

        /// <summary>Up to <paramref name="most"/> games not yet started, or else games being played elsewhere.</summary>
        public List<int> TakeBatch(int most, out bool again)
        {
            lock (_left)
            {
                again = _left.Count == 0;
                var batch = !again
                    ? _left.Take(most).ToList()
                    : _copies.Where(x => x.Value == 1 && !_done.Contains(x.Key)).Select(x => x.Key).OrderBy(g => _started[g]).Take(most).ToList();
                foreach (var g in batch)
                {
                    _left.Remove(g);
                    Start(g);
                }
                return batch;
            }
        }

        /// <summary>Whether this is the game's first result, the one that counts.</summary>
        public bool Finish(int game)
        {
            lock (_left)
                return _done.Add(game);
        }

        public bool IsDone(int game)
        {
            lock (_left)
                return _done.Contains(game);
        }

        /// <summary>These copies stopped: a game with no result and no other copy goes back in.</summary>
        public void Release(IEnumerable<int> games)
        {
            lock (_left)
                foreach (var g in games)
                    if ((_copies[g] -= 1) == 0)
                    {
                        _copies.Remove(g);
                        if (!_done.Contains(g))
                            _left.Add(g);
                    }
        }

        public bool AllDone
        {
            get { lock (_left) return _done.Count == games; }
        }
    }

    static readonly string Home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MTGBotWorker");

    /// <summary>The workers in the keys file (<c>1</c>: the usual one) by machine name, less this machine.</summary>
    static Dictionary<string, string> Keys(string spec)
    {
        var keysFile = spec == "1" ? Path.Combine(Home, "keys.json") : spec;
        if (!File.Exists(keysFile))
        {
            Console.Error.WriteLine($"No workers: {keysFile} doesn't exist (MTGBotWorker\\deploy-worker.ps1 -Package makes it).");
            return [];
        }
        var keys = new Dictionary<string, string>(JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(keysFile)) ?? [], StringComparer.OrdinalIgnoreCase);
        // This machine plays its share through its own threads.
        keys.Remove(Environment.MachineName);
        return keys;
    }

    public static Task Run(string spec, string rulesPath, IEnumerable<string> settings, string a, string b, GameQueue queue, Action<GameResult, string> record, CancellationToken stop)
    {
        var keys = Keys(spec);
        if (keys.Count == 0)
            return Task.CompletedTask;
        foreach (var machine in keys.Keys.Order())
            Note(machine, "listed", "in keys.json");
        var bundle = new Lazy<(string Hash, string Zip)>(() => Bundle(rulesPath, a, b), LazyThreadSafetyMode.ExecutionAndPublication);
        // The settings again, for the worker: its rules file is the bundle's, and it plays the games it's given.
        var passed = settings.Where(x => x.Split('=', 2)[0] is not ("workers" or "parallel" or "stop" or "games" or "verbose")).ToList();
        return Task.WhenAll(keys.Select(x => Task.Run(() => Worker(x.Key, x.Value, bundle, passed, queue, record, stop))));
    }

    static async Task Worker(string machine, string key, Lazy<(string Hash, string Zip)> bundle, List<string> settings, GameQueue queue, Action<GameResult, string> record, CancellationToken stop)
    {
        using var http = new HttpClient { BaseAddress = new Uri($"http://{machine}:{Port}/"), Timeout = TimeSpan.FromMinutes(5) };
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key);
        var failures = 0;
        var updateTurnedDown = false;
        var joined = false;
        while (!stop.IsCancellationRequested && !queue.AllDone && failures < 3)
        {
            int cores;
            try
            {
                using var health = await http.GetAsync("api/health", stop);
                health.EnsureSuccessStatusCode();
                var answer = await health.Content.ReadFromJsonAsync<JsonElement>(stop);
                cores = answer.GetProperty("cores").GetInt32();
                if (!joined)
                {
                    joined = true;
                    RunLog.Current?.Event("worker", new { machine, kind = "joined", text = $"{cores} cores, build {answer.GetProperty("version").GetString()}", cores, version = answer.GetProperty("version").GetString() });
                }
                if (!updateTurnedDown && Current.Value is { } current && answer.GetProperty("version").GetString() is var version && version != current.Version
                    && answer.GetProperty("running").GetInt32() == 0)
                {
                    updateTurnedDown = !await Update(http, machine, version, current, stop);
                    continue;
                }
                var (hash, zip) = bundle.Value;
                using var has = await http.GetAsync($"api/bundles/{hash}", stop);
                if (has.StatusCode == System.Net.HttpStatusCode.NotFound)
                {
                    Note(machine, "bundle", $"sending bundle {hash}...");
                    await using var file = File.OpenRead(zip);
                    using var put = await http.PutAsync($"api/bundles/{hash}", new StreamContent(file), stop);
                    put.EnsureSuccessStatusCode();
                }
            }
            catch (Exception ex) when (!stop.IsCancellationRequested)
            {
                Note(machine, "unavailable", $"not available ({ex.Message}); trying again in two minutes.");
                failures++;
                await Delay(TimeSpan.FromMinutes(2), queue, stop);
                continue;
            }

            // A game's own rollouts run in parallel too: a quarter of the cores in games keeps them all busy, as here.
            var parallel = Math.Max(1, cores / 4);
            var batch = queue.TakeBatch(parallel * 2, out var again);
            if (batch.Count == 0)
            {
                // Every game is started and has a second copy: one may yet fail and come back.
                await Delay(TimeSpan.FromSeconds(10), queue, stop);
                continue;
            }
            if (again)
                Note(machine, "again", $"playing {FormatGames(batch)} too, as they're taking a while elsewhere.");
            var done = new HashSet<int>();
            string job = null;
            var overtaken = false;
            try
            {
                using var post = await http.PostAsJsonAsync("api/jobs", new
                {
                    bundle = bundle.Value.Hash,
                    exe = "app/ConsoleUtility.exe",
                    args = new[] { "arena", "rules.jsonl" }.Concat(settings).Concat([$"games={FormatGames(batch)}", $"parallel={parallel}"]).ToArray(),
                    env = Environment.GetEnvironmentVariable("DOTNET_GCgen0size") is { } gen0 ? new Dictionary<string, string> { ["DOTNET_GCgen0size"] = gen0 } : null,
                }, stop);
                if (post.StatusCode == System.Net.HttpStatusCode.Conflict)
                {
                    // Busy with someone else's job: wait for it (the batch goes back in below).
                    await Delay(TimeSpan.FromMinutes(1), queue, stop);
                    continue;
                }
                post.EnsureSuccessStatusCode();
                job = (await post.Content.ReadFromJsonAsync<JsonElement>(stop)).GetProperty("id").GetString();
                RunLog.Current?.Event("worker", new { machine, kind = "batch", text = $"job {job}: games {FormatGames(batch)}, {parallel} at once", job, games = batch, parallel, again });
                long next = 0;
                var quiet = DateTime.UtcNow;
                while (true)
                {
                    await Delay(TimeSpan.FromSeconds(3), stop);
                    if (stop.IsCancellationRequested)
                        break;
                    using var poll = await http.GetAsync($"api/jobs/{job}?from={next}", stop);
                    poll.EnsureSuccessStatusCode();
                    var state = await poll.Content.ReadFromJsonAsync<JsonElement>(stop);
                    next = state.GetProperty("next").GetInt64();
                    foreach (var line in state.GetProperty("output").GetString().Split('\n'))
                        if (line.StartsWith("GAME ") && JsonSerializer.Deserialize<GameResult>(line[5..], Json) is { } result && done.Add(result.Game))
                            record(result, machine);
                    var running = state.GetProperty("state").GetString() == "running";
                    if (running && batch.All(queue.IsDone))
                    {
                        // Its games were all finished elsewhere first.
                        overtaken = true;
                        break;
                    }
                    if (!running)
                    {
                        if (done.Count < batch.Count)
                            Note(machine, "failed", $"job {job} {state.GetProperty("state").GetString()} with {batch.Count - done.Count} games unplayed: {state.GetProperty("error").GetString()}");
                        break;
                    }
                }
                failures = overtaken || done.Count == batch.Count ? 0 : failures + 1;
                RunLog.Current?.Event("worker", new { machine, kind = "batch-done", text = $"job {job}: {done.Count} of {batch.Count} played{(overtaken ? ", the rest finished elsewhere first" : "")}", job, played = done.ToList(), overtaken });
            }
            catch (Exception ex) when (!stop.IsCancellationRequested)
            {
                Note(machine, "error", ex.Message);
                failures++;
            }
            finally
            {
                if ((stop.IsCancellationRequested || overtaken) && job is not null)
                {
                    try { using var _ = await http.DeleteAsync($"api/jobs/{job}"); }
                    catch (Exception) { }
                }
                if (!stop.IsCancellationRequested)
                    queue.Release(batch);
            }
        }
        if (failures >= 3)
            Note(machine, "gave-up", "given up on after three failures in a row.");
    }

    /// <summary>
    /// <c>workers [keys=1] [update=1]</c>: each worker's build, cores and jobs; with <c>update=1</c>, the idle ones running
    /// another build than the current one (published again first if its sources changed) are updated.
    /// </summary>
    public static void Status(IEnumerable<string> settings)
    {
        var options = settings.Select(x => x.Split('=', 2)).Where(x => x.Length == 2).ToDictionary(x => x[0], x => x[1]);
        var update = options.GetValueOrDefault("update") == "1";
        var current = Current.Value;
        Console.WriteLine(current is { } build ? $"Current worker build: {build.Version}" : "No current worker build (no MTGBotWorker project here, and none published before).");
        Task.WaitAll(Keys(options.GetValueOrDefault("keys", "1")).OrderBy(x => x.Key).Select(async x =>
        {
            using var http = new HttpClient { BaseAddress = new Uri($"http://{x.Key}:{Port}/"), Timeout = TimeSpan.FromMinutes(5) };
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", x.Value);
            try
            {
                var answer = await http.GetFromJsonAsync<JsonElement>("api/health");
                var version = answer.GetProperty("version").GetString();
                var running = answer.GetProperty("running").GetInt32();
                var stale = current is { } c && version != c.Version;
                Console.WriteLine($"{x.Key}: build {version}{(stale ? " (not current)" : "")}, {answer.GetProperty("cores").GetInt32()} cores, {running} job(s) running, {answer.GetProperty("bundles").GetInt32()} bundle(s)");
                if (update && stale)
                    if (running > 0)
                        Console.WriteLine($"{x.Key}: busy, not updated (an update would kill its jobs)");
                    else
                        await Update(http, x.Key, version, current.Value, CancellationToken.None);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"{x.Key}: not available ({ex.Message})");
            }
        }).ToArray());
    }

    /// <summary>The worker build every worker should run, published again first if the MTGBotWorker project's sources changed; null with neither.</summary>
    static readonly Lazy<(string Version, string Exe)?> Current = new(CurrentBuild, LazyThreadSafetyMode.ExecutionAndPublication);

    static (string Version, string Exe)? CurrentBuild()
    {
        var folder = Path.Combine(Home, "current");
        var exe = Path.Combine(folder, "MTGBotWorker.exe");
        try
        {
            if (Project() is { } project && SourceHash(project) is var source && (!File.Exists(exe) || ReadStamp(folder) != source))
                Publish(project, folder, source);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Publishing the worker failed ({ex.Message}); keeping the build there was.");
        }
        if (!File.Exists(exe))
            return null;
        using var file = File.OpenRead(exe);
        // The worker's version is the same: the start of its exe's hash.
        return (Convert.ToHexStringLower(SHA256.HashData(file))[..12], exe);
    }

    static string ReadStamp(string folder) => File.Exists(Path.Combine(folder, "source.txt")) ? File.ReadAllText(Path.Combine(folder, "source.txt")).Trim() : null;

    /// <summary>The MTGBotWorker project folder, above the current folder (the arena runs from the repository).</summary>
    static string Project()
    {
        for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "MTGBotWorker", "MTGBotWorker.csproj")))
                return Path.Combine(dir.FullName, "MTGBotWorker");
        return null;
    }

    /// <summary>The hash of what goes into the worker exe: its code, project and settings files.</summary>
    static string SourceHash(string project)
    {
        var files = Directory.EnumerateFiles(project, "*", SearchOption.AllDirectories)
            .Select(x => Path.GetRelativePath(project, x).Replace('\\', '/'))
            .Where(x => !x.Split('/')[0].Equals("bin", StringComparison.OrdinalIgnoreCase) && !x.Split('/')[0].Equals("obj", StringComparison.OrdinalIgnoreCase)
                && !x.StartsWith("Properties/", StringComparison.OrdinalIgnoreCase) && Path.GetExtension(x) is ".cs" or ".csproj" or ".json")
            .Order(StringComparer.Ordinal);
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var file in files)
        {
            sha.AppendData(Encoding.UTF8.GetBytes(file + "\n"));
            // Line endings don't change the build.
            sha.AppendData(Encoding.UTF8.GetBytes(File.ReadAllText(Path.Combine(project, file)).Replace("\r\n", "\n")));
        }
        return Convert.ToHexStringLower(sha.GetHashAndReset())[..32];
    }

    /// <summary>As publish-worker.ps1 does: one self-contained exe, whose bytes change only when its code does.</summary>
    static void Publish(string project, string folder, string source)
    {
        Console.Error.WriteLine("The worker's sources have changed: publishing it...");
        var temp = Path.Combine(Path.GetTempPath(), "mtgworker-" + Guid.NewGuid().ToString("N"));
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (var arg in new[] { "publish", Path.Combine(project, "MTGBotWorker.csproj"), "-c", "Release", "-r", "win-x64", "--self-contained",
            "-p:PublishSingleFile=true", "-p:IncludeNativeLibrariesForSelfExtract=true", "-p:IncludeSourceRevisionInInformationalVersion=false", "-o", temp })
            start.ArgumentList.Add(arg);
        using var process = Process.Start(start)!;
        var errors = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        try
        {
            if (process.ExitCode != 0)
                throw new InvalidOperationException($"dotnet publish exited with {process.ExitCode}: {string.Join(" ", (output + errors.Result).Split('\n').Where(x => x.Contains("error")).Take(3))}");
            Directory.CreateDirectory(folder);
            var exe = Path.Combine(folder, "MTGBotWorker.exe");
            File.Copy(Path.Combine(temp, "MTGBotWorker.exe"), exe + ".tmp", overwrite: true);
            File.Move(exe + ".tmp", exe, overwrite: true);
            File.WriteAllText(Path.Combine(folder, "source.txt"), source);
        }
        finally
        {
            try { Directory.Delete(temp, recursive: true); }
            catch (IOException) { }
        }
    }

    /// <summary>Pushes the current build to a worker and waits for it to come back on it; false if it turned it down or didn't.</summary>
    static async Task<bool> Update(HttpClient http, string machine, string from, (string Version, string Exe) current, CancellationToken stop)
    {
        Note(machine, "updating", $"updating the worker from {from ?? "an unknown build"} to {current.Version}...");
        await using (var file = File.OpenRead(current.Exe))
        {
            using var response = await http.PostAsync("api/admin/update", new StreamContent(file), stop);
            if (!response.IsSuccessStatusCode)
            {
                Note(machine, "update-refused", $"turned the update down ({(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(stop)}); using it as it is.");
                return false;
            }
        }
        // It restarts on the new build within seconds (the service's recovery starts it again).
        for (var tries = 0; tries < 45 && !stop.IsCancellationRequested; tries++)
        {
            await Delay(TimeSpan.FromSeconds(2), stop);
            try
            {
                if ((await http.GetFromJsonAsync<JsonElement>("api/health", stop)).GetProperty("version").GetString() == current.Version)
                {
                    Note(machine, "updated", $"now runs {current.Version}.");
                    return true;
                }
            }
            catch (Exception) when (!stop.IsCancellationRequested) { }
        }
        Note(machine, "update-failed", $"didn't come back on {current.Version} within 90 s (Event Viewer > Application, MTGBotWorker, on {machine} says why).");
        return false;
    }

    static async Task Delay(TimeSpan time, CancellationToken stop)
    {
        try { await Task.Delay(time, stop); }
        catch (OperationCanceledException) { }
    }

    /// <summary>A line on stderr about a worker, and the same as a <c>worker</c> event in the run's record (<see cref="RunLog"/>).</summary>
    static void Note(string machine, string kind, string text)
    {
        Console.Error.WriteLine($"{machine}: {text}");
        RunLog.Current?.Event("worker", new { machine, kind, text });
    }

    /// <summary>A wait that ends early once every game is done, so a machine that isn't answering doesn't hold up the end.</summary>
    static async Task Delay(TimeSpan time, GameQueue queue, CancellationToken stop)
    {
        for (var end = DateTime.UtcNow + time; DateTime.UtcNow < end && !queue.AllDone && !stop.IsCancellationRequested;)
            await Delay(TimeSpan.FromSeconds(1), stop);
    }

    /// <summary>
    /// The bundle: this build (app/), the rules (rules.jsonl), the decks (decks/) and the evaluation weights the agents name
    /// (at their relative paths), zipped once into the temp folder and named by the hash of what's in it.
    /// </summary>
    static (string Hash, string Zip) Bundle(string rulesPath, string a, string b)
    {
        var files = new List<(string Entry, string Path)>();
        var app = AppContext.BaseDirectory;
        foreach (var path in Directory.EnumerateFiles(app, "*", SearchOption.AllDirectories).Where(x => !x.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase)))
            files.Add(("app/" + Path.GetRelativePath(app, path).Replace('\\', '/'), path));
        files.Add(("rules.jsonl", rulesPath));
        if (Directory.Exists("decks"))
            foreach (var path in Directory.EnumerateFiles("decks", "*", SearchOption.AllDirectories))
                files.Add((Path.GetRelativePath(".", path).Replace('\\', '/'), path));
        foreach (var spec in new[] { a, b })
            foreach (var setting in spec.Split(',').Skip(1).Select(x => x.Split('=', 2)).Where(x => x.Length == 2 && x[0] == "eval"))
                if (!Path.IsPathRooted(setting[1]) && File.Exists(setting[1]))
                    files.Add((setting[1].Replace('\\', '/'), setting[1]));
        files = files.DistinctBy(x => x.Entry).OrderBy(x => x.Entry, StringComparer.Ordinal).ToList();

        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var (entry, path) in files)
        {
            sha.AppendData(Encoding.UTF8.GetBytes(entry + "\n"));
            using var file = File.OpenRead(path);
            sha.AppendData(SHA256.HashData(file));
        }
        var hash = Convert.ToHexStringLower(sha.GetHashAndReset())[..32];
        var zip = Path.Combine(Path.GetTempPath(), "mtgbundles", hash + ".zip");
        if (!File.Exists(zip))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(zip)!);
            var temp = zip + ".tmp";
            using (var archive = ZipFile.Open(temp, ZipArchiveMode.Create))
                foreach (var (entry, path) in files)
                    archive.CreateEntryFromFile(path, entry, CompressionLevel.Fastest);
            File.Move(temp, zip, overwrite: true);
        }
        return (hash, zip);
    }
}
