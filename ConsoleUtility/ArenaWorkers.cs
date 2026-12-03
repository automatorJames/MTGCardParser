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

    public static Task Run(string spec, string rulesPath, IEnumerable<string> settings, string a, string b, GameQueue queue, Action<GameResult> record, CancellationToken stop)
    {
        var keysFile = spec == "1" ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MTGBotWorker", "keys.json") : spec;
        if (!File.Exists(keysFile))
        {
            Console.Error.WriteLine($"No workers: {keysFile} doesn't exist (MTGBotWorker\\deploy-worker.ps1 -Package makes it).");
            return Task.CompletedTask;
        }
        var keys = new Dictionary<string, string>(JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(keysFile)) ?? [], StringComparer.OrdinalIgnoreCase);
        // This machine plays its share through its own threads.
        keys.Remove(Environment.MachineName);
        foreach (var machine in keys.Keys.Order())
            Console.Error.WriteLine($"Worker: {machine}");
        var bundle = new Lazy<(string Hash, string Zip)>(() => Bundle(rulesPath, a, b), LazyThreadSafetyMode.ExecutionAndPublication);
        // The settings again, for the worker: its rules file is the bundle's, and it plays the games it's given.
        var passed = settings.Where(x => x.Split('=', 2)[0] is not ("workers" or "parallel" or "stop" or "games" or "verbose")).ToList();
        return Task.WhenAll(keys.Select(x => Task.Run(() => Worker(x.Key, x.Value, bundle, passed, queue, record, stop))));
    }

    static async Task Worker(string machine, string key, Lazy<(string Hash, string Zip)> bundle, List<string> settings, GameQueue queue, Action<GameResult> record, CancellationToken stop)
    {
        using var http = new HttpClient { BaseAddress = new Uri($"http://{machine}:{Port}/"), Timeout = TimeSpan.FromMinutes(5) };
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key);
        var failures = 0;
        while (!stop.IsCancellationRequested && !queue.AllDone && failures < 3)
        {
            int cores;
            try
            {
                using var health = await http.GetAsync("api/health", stop);
                health.EnsureSuccessStatusCode();
                var answer = await health.Content.ReadFromJsonAsync<JsonElement>(stop);
                cores = answer.GetProperty("cores").GetInt32();
                var (hash, zip) = bundle.Value;
                using var has = await http.GetAsync($"api/bundles/{hash}", stop);
                if (has.StatusCode == System.Net.HttpStatusCode.NotFound)
                {
                    Console.Error.WriteLine($"{machine}: sending bundle {hash}...");
                    await using var file = File.OpenRead(zip);
                    using var put = await http.PutAsync($"api/bundles/{hash}", new StreamContent(file), stop);
                    put.EnsureSuccessStatusCode();
                }
            }
            catch (Exception ex) when (!stop.IsCancellationRequested)
            {
                Console.Error.WriteLine($"{machine}: not available ({ex.Message}); trying again in two minutes.");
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
                Console.Error.WriteLine($"{machine}: playing {FormatGames(batch)} too, as they're taking a while elsewhere.");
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
                            record(result);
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
                            Console.Error.WriteLine($"{machine}: job {job} {state.GetProperty("state").GetString()} with {batch.Count - done.Count} games unplayed: {state.GetProperty("error").GetString()}");
                        break;
                    }
                }
                failures = overtaken || done.Count == batch.Count ? 0 : failures + 1;
            }
            catch (Exception ex) when (!stop.IsCancellationRequested)
            {
                Console.Error.WriteLine($"{machine}: {ex.Message}");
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
            Console.Error.WriteLine($"{machine}: given up on after three failures in a row.");
    }

    static async Task Delay(TimeSpan time, CancellationToken stop)
    {
        try { await Task.Delay(time, stop); }
        catch (OperationCanceledException) { }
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
