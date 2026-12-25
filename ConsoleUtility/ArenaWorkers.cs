using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MTGEngine.Agents.Search;

namespace ConsoleUtility;

/// <summary>
/// Plays an arena's games on a pool of boxes: this machine, and the bot workers (<c>MTGBotWorker</c>, a Windows service
/// on other machines). The workers are the machines in <c>%LocalAppData%\MTGBotWorker\keys.json</c> (<c>workers=1</c>,
/// which deploy-worker.ps1 -Package fills) or in another file of the same shape (<c>workers=path</c>): machine name to API
/// key. <c>workers=NAME,NAME</c> takes only those machines of the usual file, and <c>NAME:1</c> keeps one job on that one instead of two, as full as the two would be: its other slot stays free for someone else's.
/// <para>
/// Every box is treated alike. Each takes batches of games from one queue (twice as many as it plays at once: half
/// its cores, or <c>parallel</c> here), plays a batch as <c>arena … games=…</c> in a process of its own, and reports
/// each game as it finishes, so <c>stop=1</c> sees every machine's games. A box that fails or stops answering has its
/// batch put back for the others; once every game has started, an idle box also plays one still running elsewhere, and
/// the first result counts. On a worker, the process runs in a bundle: this build of ConsoleUtility, the rules file, the
/// decks and any evaluation weights the agents read, sent once and named by its content's hash. Here, it's this build.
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
        readonly Dictionary<int, string> _playedOn = [];
        readonly HashSet<int> _done = [];

        void Start(int game, string machine = null)
        {
            _copies[game] = _copies.GetValueOrDefault(game) + 1;
            _started.TryAdd(game, Environment.TickCount64);
            if (machine is not null)
                _playedOn.TryAdd(game, machine);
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

        /// <summary>
        /// Up to <paramref name="most"/> games not yet started, or else games being played on another machine (a second copy
        /// on the same machine, in its other lane, would be no quicker).
        /// </summary>
        public List<int> TakeBatch(int most, string machine, out bool again)
        {
            lock (_left)
            {
                again = _left.Count == 0;
                var batch = !again
                    ? _left.Take(most).ToList()
                    : _copies.Where(x => x.Value == 1 && !_done.Contains(x.Key) && _playedOn.GetValueOrDefault(x.Key) != machine)
                        .Select(x => x.Key).OrderBy(g => _started[g]).Take(most).ToList();
                foreach (var g in batch)
                {
                    _left.Remove(g);
                    Start(g, machine);
                }
                return batch;
            }
        }

        /// <summary>A game that needn't be played: an earlier run's file has it (<see cref="GameRecordFile"/>).</summary>
        public void Skip(int game)
        {
            lock (_left)
                if (_left.Remove(game))
                    _done.Add(game);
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
                        _playedOn.Remove(g);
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

    /// <summary>The machines a run names (<c>NAME</c>, <c>NAME:1</c>) with the jobs to keep on each; null for a keys file (or <c>1</c>, the usual one).</summary>
    static List<(string Machine, int Jobs)> Named(string spec) =>
        // (Not a file's path, but names: letters, digits and dashes, no dot or slash.)
        spec == "1" || File.Exists(spec) || !spec.All(c => char.IsLetterOrDigit(c) || c is '-' or ',' or ':') ? null
            : spec.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Split(':')).Select(x => (x[0], x.Length < 2 ? Lanes : Math.Clamp(int.Parse(x[1]), 1, Lanes))).ToList();

    /// <summary>The workers in the keys file (<c>1</c>: the usual one; machine names: those of the usual one) by machine name, less this machine.</summary>
    static Dictionary<string, string> Keys(string spec)
    {
        var only = Named(spec)?.Select(x => x.Machine).ToList();
        var keysFile = spec == "1" || only is not null ? Path.Combine(Home, "keys.json") : spec;
        if (!File.Exists(keysFile))
        {
            Console.Error.WriteLine($"No workers: {keysFile} doesn't exist (MTGBotWorker\\deploy-worker.ps1 -Package makes it).");
            return [];
        }
        var keys = new Dictionary<string, string>(JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(keysFile)) ?? [], StringComparer.OrdinalIgnoreCase);
        // This machine is a box of its own (LocalBox), not a worker.
        keys.Remove(Environment.MachineName);
        if (only is null)
            return keys;
        foreach (var unknown in only.Where(x => !keys.ContainsKey(x)))
            Console.Error.WriteLine($"No worker {unknown} in {keysFile}.");
        return only.Where(keys.ContainsKey).Distinct(StringComparer.OrdinalIgnoreCase).ToDictionary(x => x, x => keys[x], StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Plays the queue's games on every box: this machine (<paramref name="here"/> games at once, 0 for none) and each
    /// worker in the keys file. They're alike: each takes batches from the queue, plays them as <c>arena … games=…</c> in
    /// a process of its own, reports each game as it finishes, and has its process stopped when its games all finish
    /// elsewhere first or the run stops.
    /// </summary>
    public static Task Run(string spec, string rulesPath, IEnumerable<string> settings, string a, string b, int here, GameQueue queue, Action<GameResult, string> record, CancellationToken stop)
    {
        // The settings again, for a box: it plays the games it's given, as many at once as it's told.
        var passed = settings.Where(x => x.Split('=', 2)[0] is not ("workers" or "fill" or "parallel" or "stop" or "games" or "verbose" or "why" or "against" or "record" or "compare"))
            .Concat(settings.Any(x => x.StartsWith("record=")) ? ["record=1"] : []).Concat(settings.Any(x => x.StartsWith("compare=")) ? ["compare=1"] : []).ToList();
        return Run(spec, rulesPath, new Work("arena", "games", passed, [a, b], (line, machine) =>
        {
            if (!line.StartsWith("GAME ") || JsonSerializer.Deserialize<GameResult>(line[5..], Json) is not { } result)
                return null;
            record(result, machine);
            return result.Game;
        }, Fill: settings.LastOrDefault(x => x.StartsWith("fill=")) is { } fill ? double.Parse(fill[5..], System.Globalization.CultureInfo.InvariantCulture) : 0.5,
            Jobs: settings.LastOrDefault(x => x.StartsWith("record=")) is { } recorded ? recorded[7..] + ".jobs" : null), here, queue, stop);
    }

    /// <summary>
    /// What the boxes play: ConsoleUtility's <paramref name="Command"/> with <paramref name="Settings"/> and the batch as
    /// <c><paramref name="BatchKey"/>=0-7,12</c>. <paramref name="OnLine"/> reads each line a batch prints, with the box's
    /// machine, and returns the game it finished, if it's a game's result. <paramref name="Agents"/> name any files the
    /// boxes need (an <c>eval=</c> file). A batch is <paramref name="Rounds"/> times the games a process plays at once: many where a game takes a tenth of a second, as starting the process takes longer.
    /// A worker plays <paramref name="Fill"/> times as many games at once as it has cores (threads, that is): half, where a game's rollouts keep about two busy; all, where a game is one thread's work.
    /// <paramref name="Jobs"/> names the file its jobs are kept in (<see cref="JobLedger"/>), those an earlier run left ended first.
    /// </summary>
    public sealed record Work(string Command, string BatchKey, IReadOnlyList<string> Settings, IReadOnlyList<string> Agents, Func<string, string, int?> OnLine, int Rounds = 2, double Fill = 0.5, string Jobs = null);

    public static async Task Run(string spec, string rulesPath, Work work, int here, GameQueue queue, CancellationToken stop)
    {
        var boxes = new List<Box>();
        if (here > 0)
            boxes.Add(new LocalBox(rulesPath, work, here));
        var keys = spec is "0" or "" ? [] : Keys(spec);
        var bundle = new Lazy<(string Hash, string Zip)>(() => Bundle(rulesPath, work.Agents), LazyThreadSafetyMode.ExecutionAndPublication);
        var named = Named(spec) ?? [];
        boxes.AddRange(keys.OrderBy(x => x.Key).Select(x => new RemoteBox(x.Key, x.Value, bundle, work)
        {
            Jobs = named.Where(n => n.Machine.Equals(x.Key, StringComparison.OrdinalIgnoreCase)).Select(n => n.Jobs).DefaultIfEmpty(Lanes).First(),
        }));
        foreach (var box in boxes)
            Note(box.Machine, "listed", box is LocalBox ? "this machine" : "in keys.json");
        var ledger = work.Jobs is null ? null : new JobLedger(work.Jobs);
        await EndLeft(ledger, spec, bundle, work);
        // Two lanes a box, each playing half its games: while one waits on its batch's slowest game, the other keeps the cores busy.
        await Task.WhenAll(boxes.SelectMany(box => Enumerable.Range(0, box.Jobs).Select(_ => Task.Run(() => Play(box, queue, work.OnLine, work.Rounds, box is RemoteBox ? ledger : null, stop)))));
        // (Those it lost sight of, a worker not answering for a while.)
        await EndLeft(ledger, spec, bundle, work);
        foreach (var box in boxes)
            (box as IDisposable)?.Dispose();
    }

    /// <summary>Ends the jobs the ledger has open, on whichever worker they are; one that doesn't answer keeps its own there for the next time.</summary>
    static async Task EndLeft(JobLedger ledger, string spec, Lazy<(string Hash, string Zip)> bundle, Work work)
    {
        if (ledger is null || ledger.Open is not { Count: > 0 } left)
            return;
        // (Also on a machine this run doesn't use.)
        var keys = Keys(Named(spec) is null ? spec : "1");
        await Task.WhenAll(left.GroupBy(x => x.Machine).Select(async jobs =>
        {
            if (!keys.TryGetValue(jobs.Key, out var key))
                return;
            using var box = new RemoteBox(jobs.Key, key, bundle, work);
            foreach (var (machine, job) in jobs)
                try
                {
                    using var patience = new CancellationTokenSource(TimeSpan.FromSeconds(20));
                    var running = await box.IsRunning(job, patience.Token);
                    if (running && !await box.Stop(job))
                        continue;
                    ledger.Ended(machine, job);
                    if (running)
                        Note(machine, "ended", $"job {job}, left over from an earlier run, is ended.");
                }
                catch (Exception ex)
                {
                    Note(machine, "left", $"job {job} is left over and couldn't be asked about ({ex.Message}).");
                    return;
                }
        }));
    }

    /// <summary>Jobs a box runs at once for an arena (a worker needs to take as many: MTGBotWorker's Jobs setting).</summary>
    const int Lanes = 2;

    /// <summary>A machine that plays batches of games, each in a process (a job) it can be asked about and can stop.</summary>
    abstract class Box(string machine)
    {
        public string Machine => machine;

        /// <summary>The jobs of this run it is given at once, which share its games between them.</summary>
        public int Jobs { get; init; } = Lanes;

        /// <summary>Gets ready for a batch (says it has joined, the first time) and says how many games it plays at once; null to ask again straight away (it was just updated). Throws if it isn't available.</summary>
        public abstract Task<int?> Prepare(GameQueue queue, CancellationToken stop);

        /// <summary>Starts playing the games; null if it's busy with someone else's job.</summary>
        public abstract Task<string> Start(IReadOnlyList<int> games, int parallel, CancellationToken stop);

        /// <summary>The job's state, and its output from character <paramref name="from"/> in whole lines.</summary>
        public abstract Task<(string State, string Output, long Next, string Error)> Poll(string job, long from, CancellationToken stop);

        /// <summary>Ends a job; whether it's known to have ended.</summary>
        public abstract Task<bool> Stop(string job);
    }

    /// <summary>A worker: the MTGBotWorker service on another machine, which plays a batch in its copy of the bundle.</summary>
    sealed class RemoteBox : Box, IDisposable
    {
        readonly HttpClient _http;
        readonly Lazy<(string Hash, string Zip)> _bundle;
        readonly Work _work;
        readonly SemaphoreSlim _preparing = new(1, 1);
        bool _joined, _updateTurnedDown;

        public RemoteBox(string machine, string key, Lazy<(string Hash, string Zip)> bundle, Work work) : base(machine)
        {
            _http = new HttpClient { BaseAddress = new Uri($"http://{machine}:{Port}/"), Timeout = TimeSpan.FromMinutes(5) };
            _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key);
            (_bundle, _work) = (bundle, work);
        }

        public override async Task<int?> Prepare(GameQueue queue, CancellationToken stop)
        {
            // One lane at a time: an update or a bundle is done once, and the other lane sees it done.
            await _preparing.WaitAsync(stop);
            try { return await PrepareOnce(stop); }
            finally { _preparing.Release(); }
        }

        async Task<int?> PrepareOnce(CancellationToken stop)
        {
            using var health = await _http.GetAsync("api/health", stop);
            health.EnsureSuccessStatusCode();
            var answer = await health.Content.ReadFromJsonAsync<JsonElement>(stop);
            var cores = answer.GetProperty("cores").GetInt32();
            var version = answer.GetProperty("version").GetString();
            if (!_joined)
            {
                _joined = true;
                RunLog.Current?.Event("worker", new { machine = Machine, kind = "joined", text = $"{cores} cores, build {version}", cores, version, parallel = AtOnce(cores) });
            }
            if (!_updateTurnedDown && Current.Value is { } current && version != current.Version && answer.GetProperty("running").GetInt32() == 0)
            {
                _updateTurnedDown = !await Update(_http, Machine, version, current, stop);
                return null;
            }
            var (hash, zip) = _bundle.Value;
            using var has = await _http.GetAsync($"api/bundles/{hash}", stop);
            if (has.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                Note(Machine, "bundle", $"sending bundle {hash}...");
                await using var file = File.OpenRead(zip);
                using var put = await _http.PutAsync($"api/bundles/{hash}", new StreamContent(file), stop);
                put.EnsureSuccessStatusCode();
            }
            return AtOnce(cores);
        }

        /// <summary>The games to play at once on so many cores.</summary>
        int AtOnce(int cores) => Math.Max(1, (int)(cores * _work.Fill));

        public override async Task<string> Start(IReadOnlyList<int> games, int parallel, CancellationToken stop)
        {
            using var post = await _http.PostAsJsonAsync("api/jobs", new
            {
                bundle = _bundle.Value.Hash,
                exe = "app/ConsoleUtility.exe",
                args = new[] { _work.Command, "rules.jsonl" }.Concat(_work.Settings).Concat([$"{_work.BatchKey}={FormatGames(games)}", $"parallel={parallel}"]).ToArray(),
                env = Environment.GetEnvironmentVariable("DOTNET_GCgen0size") is { } gen0 ? new Dictionary<string, string> { ["DOTNET_GCgen0size"] = gen0 } : null,
            }, stop);
            if (post.StatusCode == System.Net.HttpStatusCode.Conflict)
                return null;
            post.EnsureSuccessStatusCode();
            return (await post.Content.ReadFromJsonAsync<JsonElement>(stop)).GetProperty("id").GetString();
        }

        public override async Task<(string State, string Output, long Next, string Error)> Poll(string job, long from, CancellationToken stop)
        {
            using var poll = await _http.GetAsync($"api/jobs/{job}?from={from}", stop);
            poll.EnsureSuccessStatusCode();
            var state = await poll.Content.ReadFromJsonAsync<JsonElement>(stop);
            return (state.GetProperty("state").GetString(), state.GetProperty("output").GetString(), state.GetProperty("next").GetInt64(), state.GetProperty("error").GetString());
        }

        public override async Task<bool> Stop(string job)
        {
            try
            {
                using var answer = await _http.DeleteAsync($"api/jobs/{job}");
                return answer.IsSuccessStatusCode || answer.StatusCode == System.Net.HttpStatusCode.NotFound;
            }
            catch (Exception) { return false; }
        }

        /// <summary>Whether a job is being played; one the worker doesn't know (it was started again since) isn't.</summary>
        public async Task<bool> IsRunning(string job, CancellationToken stop)
        {
            using var poll = await _http.GetAsync($"api/jobs/{job}", stop);
            if (poll.StatusCode == System.Net.HttpStatusCode.NotFound)
                return false;
            poll.EnsureSuccessStatusCode();
            return (await poll.Content.ReadFromJsonAsync<JsonElement>(stop)).GetProperty("state").GetString() == "running";
        }

        public void Dispose()
        {
            _http.Dispose();
            _preparing.Dispose();
        }
    }

    /// <summary>This machine, as one more box: a batch is this build's <c>arena … games=…</c> in a child process, as on a worker.</summary>
    sealed class LocalBox(string rulesPath, Work work, int parallel) : Box(Environment.MachineName)
    {
        sealed class Job(Process process)
        {
            public Process Process => process;
            public readonly StringBuilder Output = new();
            public readonly Queue<string> Errors = new();
        }

        readonly Dictionary<string, Job> _jobs = [];
        int _joined;

        public override Task<int?> Prepare(GameQueue queue, CancellationToken stop)
        {
            if (Interlocked.Exchange(ref _joined, 1) == 0)
            {
                RunLog.Current?.Event("worker", new { machine = Machine, kind = "joined", text = $"{Environment.ProcessorCount} cores, this machine", cores = Environment.ProcessorCount, version = (string)null, parallel });
            }
            return Task.FromResult<int?>(parallel);
        }

        public override Task<string> Start(IReadOnlyList<int> games, int parallel, CancellationToken stop)
        {
            var start = new ProcessStartInfo(Environment.ProcessPath!) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
            foreach (var arg in new[] { work.Command, rulesPath }.Concat(work.Settings).Concat([$"{work.BatchKey}={FormatGames(games)}", $"parallel={parallel}"]))
                start.ArgumentList.Add(arg);
            var process = new Process { StartInfo = start, EnableRaisingEvents = true };
            var job = new Job(process);
            process.OutputDataReceived += (_, e) =>
            {
                if (e.Data is not null)
                    lock (job.Output)
                        job.Output.Append(e.Data).Append('\n');
            };
            process.ErrorDataReceived += (_, e) =>
            {
                if (e.Data is null)
                    return;
                lock (job.Errors)
                {
                    job.Errors.Enqueue(e.Data);
                    if (job.Errors.Count > 20)
                        job.Errors.Dequeue();
                }
            };
            // Normal priority, as on the workers: below normal, Windows 11 schedules a process as background work and gave
            // it about a quarter of the cores (3.4 against 12.1 on this i9).
            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            var id = $"local-{process.Id}";
            lock (_jobs)
                _jobs[id] = job;
            return Task.FromResult(id);
        }

        public override Task<(string State, string Output, long Next, string Error)> Poll(string job, long from, CancellationToken stop)
        {
            Job running;
            lock (_jobs)
                running = _jobs[job];
            // Exited first, then the output: what it printed before exiting is all there.
            var exited = running.Process.HasExited && running.Process.WaitForExit(5000);
            string output;
            lock (running.Output)
                output = running.Output.ToString((int)from, running.Output.Length - (int)from);
            string error;
            lock (running.Errors)
                error = string.Join("\n", running.Errors);
            var state = !exited ? "running" : running.Process.ExitCode == 0 ? "done" : "failed";
            if (exited)
                lock (_jobs)
                    _jobs.Remove(job);
            return Task.FromResult((state, output, from + output.Length, error));
        }

        public override Task<bool> Stop(string job)
        {
            Job running;
            lock (_jobs)
                if (!_jobs.Remove(job, out running))
                    return Task.FromResult(true);
            try { running.Process.Kill(entireProcessTree: true); }
            catch (Exception) { }
            return Task.FromResult(true);
        }
    }

    /// <summary>A lane of a box's part in the run: batches from the queue until every game is done, the run stops, or it fails three times running. It plays its share of the box's games at once: half, with two lanes.</summary>
    static async Task Play(Box box, GameQueue queue, Func<string, string, int?> onLine, int rounds, JobLedger ledger, CancellationToken stop)
    {
        var machine = box.Machine;
        var failures = 0;
        while (!stop.IsCancellationRequested && !queue.AllDone && failures < 3)
        {
            int parallel;
            try
            {
                if (await box.Prepare(queue, stop) is not { } ready)
                    continue;
                parallel = Math.Max(1, (ready + box.Jobs - 1) / box.Jobs);
            }
            catch (Exception ex) when (!stop.IsCancellationRequested)
            {
                Note(machine, "unavailable", $"not available ({ex.Message}); trying again in two minutes.");
                failures++;
                await Delay(TimeSpan.FromMinutes(2), queue, stop);
                continue;
            }

            var batch = queue.TakeBatch(parallel * rounds, machine, out var again);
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
            var (overtaken, ended) = (false, false);
            try
            {
                job = await box.Start(batch, parallel, stop);
                if (job is null)
                {
                    // Busy with someone else's job: wait for it (the batch goes back in below).
                    await Delay(TimeSpan.FromMinutes(1), queue, stop);
                    continue;
                }
                ledger?.Started(machine, job);
                RunLog.Current?.Event("worker", new { machine, kind = "batch", text = $"job {job}: games {FormatGames(batch)}, {parallel} at once", job, games = batch, parallel, again });
                long next = 0;
                while (true)
                {
                    await Delay(TimeSpan.FromSeconds(3), stop);
                    if (stop.IsCancellationRequested)
                        break;
                    var (state, output, after, error) = await box.Poll(job, next, stop);
                    next = after;
                    foreach (var line in output.Split('\n'))
                        if (onLine(line.TrimEnd('\r'), machine) is { } game)
                            done.Add(game);
                    var running = state == "running";
                    if (running && batch.All(queue.IsDone))
                    {
                        // Its games were all finished elsewhere first.
                        overtaken = true;
                        break;
                    }
                    if (!running)
                    {
                        ledger?.Ended(machine, job);
                        // (A job may end by itself before all its games are played, to be followed by a fresh one: no failure if it played some.)
                        ended = state == "done" && done.Count > 0;
                        if (done.Count < batch.Count)
                            Note(machine, ended ? "short" : "failed", $"job {job} {state} with {batch.Count - done.Count} games unplayed{(ended ? "; they go to the next" : $": {error}")}");
                        break;
                    }
                }
                failures = overtaken || ended || done.Count == batch.Count ? 0 : failures + 1;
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
                    if (await box.Stop(job))
                        ledger?.Ended(machine, job);
                if (!stop.IsCancellationRequested)
                    queue.Release(batch);
            }
        }
        if (failures >= 3)
            Note(machine, "gave-up", "given up on after three failures in a row.");
    }

    /// <summary>
    /// <c>workers [keys=1] [update=1]</c>: each worker's build, cores and jobs; with <c>update=1</c>, the idle ones running
    /// another build than the current one (published again first if its sources changed) are updated. <c>stop=ID,ID</c>: ends those jobs, those of a run
    /// that was stopped itself (its <c>events.jsonl</c> names them): a worker plays a job on whether or not anyone still asks after it.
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
                foreach (var job in options.GetValueOrDefault("stop", "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    using var stopped = await http.DeleteAsync($"api/jobs/{Uri.EscapeDataString(job)}");
                    if (stopped.IsSuccessStatusCode)
                        Console.WriteLine($"{x.Key}: job {job} ended");
                }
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
    static (string Hash, string Zip) Bundle(string rulesPath, IEnumerable<string> agents)
    {
        var files = new List<(string Entry, string Path)>();
        var app = AppContext.BaseDirectory;
        foreach (var path in Directory.EnumerateFiles(app, "*", SearchOption.AllDirectories).Where(x => !x.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase)))
            files.Add(("app/" + Path.GetRelativePath(app, path).Replace('\\', '/'), path));
        files.Add(("rules.jsonl", rulesPath));
        if (Directory.Exists("decks"))
            foreach (var path in Directory.EnumerateFiles("decks", "*", SearchOption.AllDirectories))
                files.Add((Path.GetRelativePath(".", path).Replace('\\', '/'), path));
        foreach (var folder in agents.SelectMany(x => x.Split(',').Skip(1)).Where(x => x.StartsWith("build=")).Select(x => x[6..]).Distinct())
        {
            files.Add((OtherBuild.Bundled(folder), File.Exists(Path.Combine(folder, OtherBuild.File)) ? Path.Combine(folder, OtherBuild.File)
                : throw new FileNotFoundException($"build={folder}: no {OtherBuild.File} there to send to the workers.")));
            if (File.Exists(Path.Combine(folder, OtherBuild.Program)))
                files.Add((OtherBuild.Bundled(folder, OtherBuild.Program), Path.Combine(folder, OtherBuild.Program)));
        }
        foreach (var spec in agents)
            foreach (var setting in spec.Split(',').Skip(1).Select(x => x.Split('=', 2)).Where(x => x.Length == 2 && (x[0] is "eval" or "leaf" or "policy" or "policyjudge" or "closejudge") && !x[1].StartsWith("long:")))
                if (!File.Exists(setting[1]))
                    throw new FileNotFoundException($"{setting[0]}={setting[1]}: no such file to send to the workers.");
                else
                    // A full path can't be the same on another box: it goes in evals/ by its name, where ArenaCommands looks when the path isn't there.
                    files.Add((Path.IsPathRooted(setting[1]) ? "evals/" + Path.GetFileName(setting[1]) : setting[1].Replace('\\', '/'), setting[1]));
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
