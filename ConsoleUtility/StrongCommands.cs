using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using MTGEngine.Agents;
using MTGEngine.Agents.Evaluation;
using MTGEngine.Agents.Search;
using MTGEngine.Core;

namespace ConsoleUtility;

/// <summary>
/// <c>strongplay rules.jsonl record=FILE.jsonl.gz leaf=C80.json judge=P96.json [ends=FILE.jsonl.gz endshare=0] [decks=dsk] [games=1000] [seed=1] [share=0.04 | perturn=0.4] [deals=8] [rolls=8] [horizon=2] [cap=300] [most=120] [explore=0.1] [parallel=N] [workers=1]</c>:
/// what plans are worth in good hands, for training: games by the bot of the duel service (<c>rollouts=24</c>), and at a few of its searched decisions (each taken with the
/// chance <c>share</c>, whatever it is; or, with <c>perturn</c>, one at most of each player's turn: <see cref="DecisionDraw{T}"/>) every plan the search kept is played on by search bots on both sides (<c>rolls</c> rollouts), on <c>deals</c> deals of what the player can't see,
/// the same for every plan, to the first decision after <c>horizon</c> turns past the decision's own. There three judges say how the player stands: the evaluation
/// (<c>hand</c>), a learned evaluation (<c>leaf=</c>, <c>c80</c>) and a policy model's value (<c>judge=</c>, <c>p96</c>); with <c>horizon=1</c> only by the names <c>hand1</c>, <c>c801</c> and <c>p961</c>, as the word after one turn is called at any horizon.
/// A decision is a line as the arena's <c>record=</c> writes them, with <c>"source_kind":"strong"</c>, each option's playouts one by one (<c>playouts</c>), the judges' word on the
/// plan just carried out, on a deal that isn't one of those (<c>leaf0</c>, <c>value0</c>), what the search made of it (<c>search</c>, <c>rolls</c>), and one over the chance it was taken with (<c>weight</c>).
/// <para>
/// A share of the decisions taken (<c>endshare</c>, by a draw of its own) is played to the end instead, with the judges' words after one to four turns on the way: <c>"strongend"</c>, in a file of its own
/// (<c>ends=</c>), to hold the others against.
/// </para>
/// <para>
/// The threads are kept full by one list of work for all (<see cref="Floor"/>): the playouts of the decisions begun first, those of the next, and a new game only when there are none. A game is played to its end
/// before its decisions are begun, on copies of it kept from when they were made. A decision is written as soon as its last playout is done. A decision whose playouts would take more than <c>cap</c> seconds of one thread (<c>endcap=1200</c> to the end),
/// going by the first two deals of all its plans, has fewer deals, all plans alike; a playout that takes more than <c>most</c> seconds (<c>endmost=300</c>) is given up, and stands in its place without a word. What they come to has no say in either.
/// </para>
/// <para>
/// <c>minutes=5</c> stops a run on boxes so long after the first has begun, its jobs with it. <c>fail=throw</c>, <c>fail=loop</c> and <c>fail=game</c> make a playout of each game's first decision throw or never end, or one game in four throw, to see that the job goes on.
/// </para>
/// </summary>
static class StrongCommands
{
    /// <summary>What a box prints of a decision done, and of a game with all of them done.</summary>
    sealed record Decided(int Game, int Number, bool End, byte[] Line, int Playouts, int Failed, double Seconds, byte[] Leaves = null);
    sealed record Played(int Game, int Decisions, double Seconds, string Error = null);

    /// <summary>How busy a box's process was: the processor time it took since it last said so, of what its threads could have had.</summary>
    sealed record Busy(int Process, int Threads, double At, double Seconds, double Cpu, double Paused = 0);

    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    sealed record Settings(string Decks, int Games, int Seed, double Share, double PerTurn, double EndShare, int Deals, int Rolls, int Horizon, double Cap, double EndCap, double Most, double EndMost, double Explore, int Rollouts, string Leaf, string Judge, string Fail, bool Leaves)
    {
        static string S(double x) => x.ToString(CultureInfo.InvariantCulture);

        public string Teacher(bool end) => $"service,{(PerTurn > 0 ? $"perturn={S(PerTurn)}" : $"share={S(Share)}")},rolls={Rolls},deals={Deals},{(end ? "end" : $"horizon={Horizon}")},hand,c80={Path.GetFileName(Leaf)},p96={Path.GetFileName(Judge)},cap={S(end ? EndCap : Cap)},most={S(end ? EndMost : Most)},games=service:{Rollouts},explore={S(Explore)},carried=other{(Fail is null ? "" : $",fail={Fail}")}";
    }

    /// <summary>A decision taken, with the game as it stood, and the chance it was taken with (its kind, <paramref name="End"/>, not counted).</summary>
    /// <param name="Asked">Its place in the game: among the searched decisions at first, among those taken once the game is over.</param>
    sealed record Taken(Game Game, SearchAgent Bot, int Asked, SearchedDecision Decision, bool End, double Chance);

    /// <summary>The bot, which has some of its searched decisions taken.</summary>
    sealed class Player : IGameDecisionMaker
    {
        readonly SearchAgent _bot;
        SearchedDecision _searched;
        readonly DecisionDraw<Taken> _draw;
        readonly Func<int> _number;

        public Player(SearchAgent bot, DecisionDraw<Taken> draw, Func<int> number)
        {
            (_bot, _draw, _number) = (bot, draw, number);
            bot.OnSearched = x => _searched = x;
        }

        public DecisionResponse Decide(GameState state, Decision decision) => _bot.Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision)
        {
            _searched = null;
            var response = _bot.Decide(game, decision);
            // (The game still stands at the decision: a copy of it is one to copy again.)
            if (_searched is { } searched && searched.Options.Count > 1 && game.CanCopy)
            {
                var number = _number();
                _draw.Meet(game.State.Turn, () => new(game.Copy(game.State.Players.Select(_ => (IDecisionMaker)_bot).ToList()), _bot, number, searched, false, 0));
            }
            return response;
        }
    }

    /// <summary>A player who throws from a turn on (<c>fail=game</c>).</summary>
    sealed class Halting(IDecisionMaker inner, int turn) : IGameDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => state.Turn >= turn ? throw new InvalidOperationException("made to fail") : inner.Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision) =>
            game.State.Turn >= turn ? throw new InvalidOperationException("made to fail") : inner is IGameDecisionMaker knowing ? knowing.Decide(game, decision) : inner.Decide(game.State, decision);
    }

    /// <summary>To see that a job goes on (<c>fail=throw</c>, <c>fail=loop</c>): a player whose fourth decision throws, or never comes.</summary>
    sealed class Faulty(IDecisionMaker inner, bool loops) : IGameDecisionMaker
    {
        int _asked;

        void Fail()
        {
            if (++_asked < 4)
                return;
            while (loops)
                Thread.SpinWait(1000);
            throw new InvalidOperationException("made to fail");
        }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Fail();
            return inner.Decide(state, decision);
        }

        public DecisionResponse Decide(Game game, Decision decision)
        {
            Fail();
            return inner is IGameDecisionMaker knowing ? knowing.Decide(game, decision) : inner.Decide(game.State, decision);
        }
    }

    /// <summary>
    /// Work for so many threads from one list, the lowest order first, and from <paramref name="more"/> when the list is empty; until there is none and nothing is being done that could make some.
    /// A piece that is still at it at twice the time it may take (an engine that goes round without asking anyone) is given up, and its thread replaced.
    /// </summary>
    sealed class Floor(int threads, Func<(Func<Action> Work, Action Failed, double Most)?> more)
    {
        sealed class Piece(Action failed, double most)
        {
            readonly long _begun = Environment.TickCount64;
            int _settled;
            public bool Settle() => Interlocked.Exchange(ref _settled, 1) == 0;
            public bool Late => Environment.TickCount64 - _begun > most * 2000;
            public Action Failed => failed;
        }

        readonly PriorityQueue<(Func<Action> Work, Action Failed, double Most), (long, int)> _ready = new();
        readonly HashSet<Piece> _doing = [];
        readonly object _gate = new();
        int _added;
        bool _done;

        /// <summary>The pieces given up so far, each of which may still have its thread.</summary>
        public int GivenUp { get; private set; }

        public void Add((long, int) order, Func<Action> work, Action failed, double most)
        {
            lock (_gate)
            {
                _ready.Enqueue((work, failed, most), (order.Item1, order.Item2 * 1_000_000 + _added++ % 1_000_000));
                Monitor.Pulse(_gate);
            }
        }

        public void Run()
        {
            for (var i = 0; i < threads; i++)
                Begin();
            while (true)
            {
                List<Piece> late;
                lock (_gate)
                {
                    if (_done)
                        return;
                    Monitor.Wait(_gate, 5000);
                    late = _doing.Where(x => x.Late && x.Settle()).ToList();
                }
                foreach (var piece in late)
                {
                    piece.Failed();
                    lock (_gate)
                    {
                        _doing.Remove(piece);
                        GivenUp++;
                    }
                    Begin();
                }
            }
        }

        // (Search within search within a game goes deep.)
        void Begin() => new Thread(Work, 64 << 20) { IsBackground = true }.Start();

        void Work()
        {
            while (true)
            {
                (Func<Action> Work, Action Failed, double Most) next;
                Piece piece;
                lock (_gate)
                {
                    while (true)
                    {
                        if (_done)
                            return;
                        if (_ready.TryDequeue(out next, out _))
                            break;
                        if (more() is { } another)
                        {
                            next = another;
                            break;
                        }
                        if (_doing.Count == 0)
                        {
                            _done = true;
                            Monitor.PulseAll(_gate);
                            return;
                        }
                        Monitor.Wait(_gate);
                    }
                    _doing.Add(piece = new(next.Failed, next.Most));
                }
                Action done;
                try
                {
                    done = next.Work();
                }
                catch (Exception)
                {
                    done = next.Failed;
                }
                // (Given up meanwhile: another thread is in this one's place.)
                if (!piece.Settle())
                    return;
                done();
                lock (_gate)
                {
                    _doing.Remove(piece);
                    Monitor.PulseAll(_gate);
                }
            }
        }
    }

    public static void Run(string rulesPath, IEnumerable<string> given)
    {
        given = given.ToList();
        var options = given.Select(x => x.Split('=', 2)).Where(x => x.Length == 2).ToDictionary(x => x[0], x => x[1]);
        string[] known = ["record", "ends", "leaf", "judge", "decks", "games", "seed", "share", "perturn", "endshare", "deals", "rolls", "horizon", "cap", "endcap", "most", "endmost", "explore", "rollouts", "parallel", "workers", "fill", "rounds", "minutes", "fail", "leaves", "play", "why"];
        if (options.Keys.Except(known).ToList() is { Count: > 0 } unknown)
            throw new ArgumentException($"strongplay has no {string.Join(", ", unknown)}");
        int Number(string key, int fallback) => options.TryGetValue(key, out var v) ? int.Parse(v) : fallback;
        double Real(string key, double fallback) => options.TryGetValue(key, out var v) ? double.Parse(v, CultureInfo.InvariantCulture) : fallback;
        var s = new Settings(options.GetValueOrDefault("decks", "dsk"), Number("games", 1000), Number("seed", 1), Real("share", 0.04), Real("perturn", 0), Real("endshare", 0), Math.Max(1, Number("deals", 8)), Number("rolls", 8), Math.Max(1, Number("horizon", 2)),
            Real("cap", 300), Real("endcap", 1200), Real("most", 120), Real("endmost", 300), Real("explore", 0.1), Number("rollouts", 24),
            options.GetValueOrDefault("leaf") ?? throw new ArgumentException("leaf=MODEL.json, the learned evaluation (c80)"), options.GetValueOrDefault("judge") ?? throw new ArgumentException("judge=MODEL.json, the policy model whose value judges (p96)"), options.GetValueOrDefault("fail"), options.GetValueOrDefault("leaves", "0") != "0");
        if (s.Fail is not (null or "throw" or "loop" or "game"))
            throw new ArgumentException($"fail={s.Fail}? It is throw, loop or game.");

        if (options.TryGetValue("play", out var only))
        {
            var games = new Queue<int>(ArenaWorkers.ParseGames(only).Where(g => g >= 0 && g < s.Games));
            var gate = new object();
            void Say(string what, object x)
            {
                var line = what + " " + JsonSerializer.Serialize(x, x.GetType(), Json);
                lock (gate)
                {
                    Console.WriteLine(line);
                    Console.Out.Flush();
                }
            }
            var (threads, clocked, cpu, at, paused) = (Math.Max(1, Number("parallel", 4)), Stopwatch.StartNew(), 0.0, 0.0, 0.0);
            using var telling = new Timer(_ =>
            {
                var (now, took) = (clocked.Elapsed.TotalSeconds, Process.GetCurrentProcess().TotalProcessorTime.TotalSeconds);
                var collected = GC.GetTotalPauseDuration().TotalSeconds;
                Say("BUSY", new Busy(Environment.ProcessId, threads, now, now - at, took - cpu, collected - paused));
                (at, cpu, paused) = (now, took, collected);
            }, null, 15000, 15000);
            Play(rulesPath, s, threads, () => games.TryDequeue(out var g) ? g : null, x => Say("DECIDED", x), x => Say("PLAYED", x), spinning: 3);
            // (A thread given up may still be going round.)
            Environment.Exit(0);
        }

        var wantsEnds = s.EndShare > 0;
        using var records = new DecisionFile(options.GetValueOrDefault("record") ?? throw new ArgumentException("record=FILE says where the decisions go."), s.Seed, s.Teacher(false));
        using var ends = wantsEnds ? new DecisionFile(options.GetValueOrDefault("ends") ?? throw new ArgumentException("ends=FILE says where the decisions played to the end go."), s.Seed, s.Teacher(true)) : null;
        // leaves=FILE: the positions leaf0 and value0 are of (DecisionRecord.Leaf, "after" 0), to check those words by; a file of this run alone.
        using var leaves = s.Leaves ? new FileStream(options["leaves"], FileMode.CreateNew, FileAccess.Write, FileShare.Read) : null;
        // The games with all their decisions written: a line for each beside the record. Others are played again, and what is there already isn't written twice.
        var finished = options["record"] + ".games";
        var queue = new ArenaWorkers.GameQueue(s.Games);
        var before = File.Exists(finished) ? File.ReadAllLines(finished).Select(x => int.TryParse(x, out var g) ? g : -1).Where(g => g >= 0 && g < s.Games).ToHashSet() : [];
        foreach (var g in before)
            queue.Skip(g);
        if (before.Count + records.Known > 0)
            Console.Error.WriteLine($"Going on with {options["record"]}: {before.Count} games and {records.Known} decisions there.");
        var here = Number("parallel", Math.Max(1, Environment.ProcessorCount / 2));
        RunLog.Start("strongplay", new { why = options.GetValueOrDefault("why"), games = s.Games, seed = s.Seed, parallel = here, workers = options.GetValueOrDefault("workers", "0"), settings = options });
        var clock = Stopwatch.StartNew();
        var writing = new object();
        var (done, decisions, toTheEnd, playouts, failed, seconds, said) = (0, 0, 0, 0, 0, 0.0, 0.0);
        // The pace once the boxes are at work: from a minute after the first job began (the wait for a box and the start left out) to the stop.
        var (dearest, steady, steadyFrom, stoppedAt) = (0.0, 0, double.MaxValue, 0.0);
        var errors = new Dictionary<string, int>();
        using var stop = new CancellationTokenSource();
        stop.Token.Register(() => stoppedAt = clock.Elapsed.TotalSeconds);
        void Decision(Decided x)
        {
            lock (writing)
            {
                if (!(x.End ? ends : records).Add($"{s.Seed}-{x.Game}", x.Number, x.Line))
                    return;
                leaves?.Write(x.Leaves);
                (decisions, toTheEnd, playouts, failed, seconds) = (decisions + 1, toTheEnd + (x.End ? 1 : 0), playouts + x.Playouts, failed + x.Failed, seconds + x.Seconds);
                dearest = Math.Max(dearest, x.Seconds);
                if (clock.Elapsed.TotalSeconds > steadyFrom && !stop.IsCancellationRequested)
                    steady++;
                if (clock.Elapsed.TotalSeconds > said + 60)
                {
                    said = clock.Elapsed.TotalSeconds;
                    Console.Error.WriteLine($"[{clock.Elapsed.TotalMinutes:F1} min] {decisions:N0} decisions, {done:N0} games, {playouts:N0} playouts ({failed} failed), {decisions / clock.Elapsed.TotalHours:N0} decisions an hour");
                    RunLog.Current?.Event("progress", new { done, games = s.Games, decisions, playouts });
                }
            }
        }
        void GameDone(Played x)
        {
            if (!queue.Finish(x.Game))
                return;
            lock (writing)
            {
                done++;
                seconds += x.Seconds;
                if (x.Error is not null)
                    errors[x.Error] = errors.GetValueOrDefault(x.Error) + 1;
                File.AppendAllText(finished, $"{x.Game}\n");
            }
        }
        // minutes=5: so long after the first box has begun, the run stops and ends its jobs; the same command goes on another time.
        var limit = Real("minutes", 0);
        var begun = 0;
        var (cpuSeconds, threadSeconds) = (0.0, 0.0);
        void Begun(double ago)
        {
            if (Interlocked.Exchange(ref begun, 1) != 0)
                return;
            lock (writing)
                steadyFrom = clock.Elapsed.TotalSeconds - ago + 60;
            if (limit > 0)
                stop.CancelAfter(TimeSpan.FromMinutes(limit));
        }
        void PlayHere() => Play(rulesPath, s, Math.Max(1, here), () => !stop.IsCancellationRequested && queue.TryTake(out var g) ? g : null, Decision, x =>
        {
            GameDone(x);
            queue.Release([x.Game]);
        });
        if (options.GetValueOrDefault("workers", "0") is "0" or "")
            PlayHere();
        else
        {
            var passed = given.Where(x => x.Split('=', 2)[0] is not ("workers" or "fill" or "rounds" or "parallel" or "record" or "ends" or "minutes" or "leaves" or "play" or "why")).Concat(s.Leaves ? ["leaves=1"] : []).ToList();
            try
            {
            ArenaWorkers.Run(options["workers"], rulesPath, new ArenaWorkers.Work("strongplay", "play", passed, [$"strongplay,leaf={s.Leaf},eval={s.Judge}"], (line, machine) =>
            {
                if (line.StartsWith("BUSY ") && JsonSerializer.Deserialize<Busy>(line[5..], Json) is { } busy)
                {
                    Begun(busy.At);
                    Console.Error.WriteLine($"  {machine} {busy.Process} at {busy.At:F0} s: {busy.Cpu / busy.Seconds / busy.Threads:P0} of {busy.Threads} threads, {busy.Paused / busy.Seconds:P0} of the time collecting memory");
                    // (From minute one on: before it, programs start and the first games are played.)
                    if (busy.At > 65)
                        lock (writing)
                            (cpuSeconds, threadSeconds) = (cpuSeconds + busy.Cpu, threadSeconds + busy.Seconds * busy.Threads);
                }
                if (line.StartsWith("DECIDED ") && JsonSerializer.Deserialize<Decided>(line[8..], Json) is { } decided)
                    Decision(decided);
                if (!line.StartsWith("PLAYED ") || JsonSerializer.Deserialize<Played>(line[7..], Json) is not { } result)
                    return null;
                GameDone(result);
                return result.Game;
            }, Rounds: Number("rounds", 4), Fill: Real("fill", 1), Jobs: options["record"] + ".jobs"), Math.Max(0, here), queue, stop.Token).Wait();
            }
            catch (AggregateException e) when (stop.IsCancellationRequested && e.Flatten().InnerExceptions.All(x => x is OperationCanceledException))
            {
            }
            if (!queue.AllDone && !stop.IsCancellationRequested)
                PlayHere();
        }
        var summary = $"{decisions:N0} decisions ({toTheEnd:N0} to the end) from {done:N0} games, {playouts:N0} playouts ({failed} failed) in {clock.Elapsed.TotalMinutes:N1} min: {decisions / clock.Elapsed.TotalHours:N0} decisions an hour, {seconds / Math.Max(1, decisions):N0} thread-seconds each with its share of the games; {(records.Bytes + (ends?.Bytes ?? 0)) / 1024.0 / Math.Max(1, decisions):N1} KB a decision";
        if (options.GetValueOrDefault("workers", "0") is "0" or "")
            summary += $"; {Process.GetCurrentProcess().TotalProcessorTime.TotalSeconds / clock.Elapsed.TotalSeconds / Math.Max(1, here):P0} of {here} threads kept busy";
        else if (threadSeconds > 0)
            summary += $"; {cpuSeconds / threadSeconds:P0} of the boxes' threads kept busy after their first minute";
        var span = (stoppedAt > 0 ? stoppedAt : clock.Elapsed.TotalSeconds) - steadyFrom;
        if (span > 0)
            summary += $"; {steady:N0} decisions in the {span / 60:N1} min from then on, {steady / span * 3600:N0} an hour";
        summary += $"; the dearest decision {dearest:N0} thread-seconds";
        Console.WriteLine(summary);
        foreach (var (error, times) in errors.OrderByDescending(x => x.Value))
            Console.WriteLine($"  threw {times}×: {error}");
        RunLog.Current?.Event("end", new { summary, minutes = Math.Round(clock.Elapsed.TotalMinutes, 1), decisions, playouts });
    }

    static void Play(string rulesPath, Settings s, int threads, Func<int?> nextGame, Action<Decided> decided, Action<Played> played, int spinning = int.MaxValue)
    {
        // (On another box the models are in evals/, by their names.)
        static string Find(string file) => File.Exists(file) || !Path.IsPathRooted(file) ? file : Path.Combine("evals", Path.GetFileName(file));
        var c80 = BoardEvaluator.Default.WithJson(File.ReadAllText(Find(s.Leaf)));
        var p96 = PolicyModel.Load(Find(s.Judge));
        var model = new DeckModel(NetDecks.Load(rulesPath, "decks").Where(x => x.Format == s.Decks && x.Playable).Select(x => x.Deck).ToList());
        var decks = ArenaCommands.DeckPairs(rulesPath, s.Decks, true, s.Seed, (s.Games + 1) / 2);
        Floor floor = null;
        // (A piece given up may go round for ever on its old thread. After so many a job begins no more games: it finishes what it has and ends, and the box's next job, a fresh process, plays the others.)
        floor = new Floor(threads, () => floor.GivenUp < spinning && nextGame() is { } g ? (() => OneGame(g), () => played(new(g, 0, 0, "given up: too long")), 900) : null);
        floor.Run();

        // The game, and then what to do with the decisions taken in it.
        Action OneGame(int g)
        {
            var clock = Stopwatch.StartNew();
            var taken = new List<Taken>();
            var drawn = new Random(unchecked(s.Seed * 31 + g) ^ 0x3c6ef372);
            // (Others could be taken more often, where a policy and the search disagree, say: a DecisionDraw's to say, with the right chance; and "picked" is to tell of it.)
            var draws = Enumerable.Range(0, 2).Select(_ => new DecisionDraw<Taken>(new Random(drawn.Next()), s.Share, s.PerTurn, (x, chance) => taken.Add(x with { Chance = chance, End = drawn.NextDouble() < s.EndShare }))).ToArray();
            var met = 0;
            // Games 2n and 2n + 1 are the same decks and deal, played by bots with other luck.
            var players = Enumerable.Range(0, 2).Select(i => (IDecisionMaker)new Player(SelfPlayCommands.Service(s.Seed + g + 250_000_000 + 500_000_000 * i, model, 1, rollouts: s.Rollouts, explore: s.Explore), draws[i], () => met++)).ToArray();
            // (fail=game: one of every four games stops in the middle.)
            if (s.Fail == "game" && g % 4 == 1)
                players[1] = new Halting(players[1], 9);
            Game game = null;
            string error = null;
            try
            {
                game = Game.Start(decks[g / 2], players, s.Seed + g / 2, mulligans: true);
                game.Run(maxTurns: 40);
            }
            // (The decisions before it are as good as any.)
            catch (Exception ex)
            {
                error = $"{ex.GetType().Name}: {ex.Message.Split('\n')[0]}";
            }
            foreach (var draw in draws)
                draw.TurnOver();
            taken = taken.OrderBy(x => x.Asked).Select((x, i) => x with { Asked = i }).ToList();
            return () =>
            {
                var left = taken.Count;
                void Done()
                {
                    if (Interlocked.Decrement(ref left) <= 0)
                        played(new(g, taken.Count, clock.Elapsed.TotalSeconds, error));
                }
                var spent = clock.Elapsed.TotalSeconds;
                clock.Stop();
                if (taken.Count == 0)
                {
                    left = 1;
                    Done();
                    return;
                }
                foreach (var one in taken)
                    new Judging(one, g, error is null ? game : null, Done, shared: (s, floor, c80, p96, model, decks, decided)).Begin();
            };
        }
    }

    /// <summary>The playouts of a decision, and its line once they are done.</summary>
    sealed class Judging(Taken taken, int g, Game over, Action finished, (Settings S, Floor Floor, BoardEvaluator C80, PolicyModel P96, DeckModel Model, Deck[][] Decks, Action<Decided> Decided) shared)
    {
        readonly Settings _s = shared.S;
        readonly List<(Plan Plan, double? Mean, int Rollouts)> _plans = [.. taken.Decision.Options];
        readonly IReadOnlyDictionary<string, object>[][] _entries = taken.Decision.Options.Select(_ => new IReadOnlyDictionary<string, object>[shared.S.Deals]).ToArray();
        readonly (double? Hand, double? P96)[] _carried = new (double?, double?)[taken.Decision.Options.Count];
        readonly GameState[] _there = new GameState[taken.Decision.Options.Count];
        readonly object _gate = new();
        int _left, _deals, _first, _failed;
        double _seconds;

        PlayerId Me => taken.Decision.Player;
        long Order => (long)g * 1000 + taken.Asked;
        double Most => taken.End ? _s.EndMost : _s.Most;

        public void Begin()
        {
            // Two deals of each plan first, which say what the rest would take; and each plan carried out, on a deal after all of those.
            _deals = _first = Math.Min(2, _s.Deals);
            _left = _plans.Count * (1 + _first);
            for (var plan = 0; plan < _plans.Count; plan++)
            {
                var p = plan;
                shared.Floor.Add((Order, 0), () => Carry(p), () => Count(0), Most);
                for (var deal = 0; deal < _first; deal++)
                    Ask(p, deal);
            }
        }

        void Ask(int plan, int deal) => shared.Floor.Add((Order, 0), () => PlayOn(plan, deal), () => Put(plan, deal, null, Most * 2), Most);

        Action Carry(int plan)
        {
            var clock = Stopwatch.StartNew();
            var there = taken.Bot.CarriedOn(taken.Game, Me, _plans[plan].Plan, taken.Asked, _s.Deals);
            var from = taken.Decision.State.Turn;
            var words = there is null ? default((double?, double?)) : (taken.Bot.Judged(there, from, Me), taken.Bot.Judged(there, from, Me, shared.P96.Value));
            return () =>
            {
                _carried[plan] = words;
                _there[plan] = _s.Leaves ? there : null;
                Count(clock.Elapsed.TotalSeconds);
            };
        }

        Action PlayOn(int plan, int deal)
        {
            // (Judged after four turns on the way to the end, as far as it matters how a judge does further off.)
            var horizon = taken.End ? 4 : _s.Horizon;
            var playout = taken.Bot.PlayOn(taken.Game, Me, _plans[plan].Plan, taken.Asked, deal, horizon, whole: taken.End, x => Failing(SelfPlayCommands.Service(x, shared.Model, 1, rollouts: _s.Rolls), plan == 0 && deal == _first - 1 && taken.Asked == 0), TimeSpan.FromSeconds(Most));
            var entry = playout.Leaf is null ? null : Entry(playout, deal, horizon);
            return () => Put(plan, deal, entry, playout.Seconds);
        }

        IDecisionMaker Failing(IDecisionMaker player, bool here) => here && _s.Fail is "throw" or "loop" ? new Faulty(player, _s.Fail == "loop") : player;

        Dictionary<string, object> Entry(SearchAgent.StudiedPlayout playout, int deal, int horizon)
        {
            var from = taken.Decision.State.Turn;
            var entry = new Dictionary<string, object> { ["deal"] = deal };
            void Judge(string after, GameState at)
            {
                var alive = at is { Over: false };
                entry["hand" + after] = alive ? Math.Round(taken.Bot.Judged(at, from, Me), 4) : null;
                entry["c80" + after] = alive ? Math.Round(taken.Bot.Judged(at, from, Me, shared.C80.WinProbability), 4) : null;
                entry["p96" + after] = alive ? Math.Round(taken.Bot.Judged(at, from, Me, shared.P96.Value), 4) : null;
            }
            // (The names without a number are of two turns or more: with a horizon of one, its word is hand1 and there is no other.)
            if (_s.Horizon > 1 || taken.End)
                Judge("", playout.At[_s.Horizon]);
            // (0: when this turn is over; one that went by with nothing to decide after it is told by the next, as the others are.)
            Judge("0", playout.At[0] ?? playout.At[1]);
            for (var turn = 1; turn <= horizon; turn++)
                if (turn != _s.Horizon || turn == 1)
                    Judge($"{turn}", playout.At[turn]);
            // (A game no one has won by turn 40 is a draw.)
            var ended = taken.End || playout.At[_s.Horizon].Over;
            entry["won"] = !ended ? null : playout.Won is { } won ? won ? 1.0 : 0.0 : 0.5;
            entry["turns"] = ended ? playout.Turns : _s.Horizon;
            return entry;
        }

        void Put(int plan, int deal, IReadOnlyDictionary<string, object> entry, double seconds)
        {
            var after = _s.Horizon > 1 || taken.End ? "" : "1";
            _entries[plan][deal] = entry ?? new Dictionary<string, object> { ["deal"] = deal, ["hand" + after] = null, ["c80" + after] = null, ["p96" + after] = null, ["won"] = null, ["turns"] = null };
            if (entry is null)
                Interlocked.Increment(ref _failed);
            Count(seconds);
        }

        void Count(double seconds)
        {
            lock (_gate)
            {
                _seconds += seconds;
                if (--_left > 0)
                    return;
                if (_deals == _first && _s.Deals > _first)
                {
                    var cap = taken.End ? _s.EndCap : _s.Cap;
                    var deals = Math.Clamp((int)(cap / Math.Max(0.001, _seconds / _first)), _first, _s.Deals);
                    if (deals > _first)
                    {
                        (_left, _deals) = (_plans.Count * (deals - _first), deals);
                        for (var deal = _first; deal < deals; deal++)
                            for (var plan = 0; plan < _plans.Count; plan++)
                                Ask(plan, deal);
                        return;
                    }
                }
            }
            Finish();
        }

        void Finish()
        {
            try
            {
                var x = taken.Decision;
                var decks = shared.Decks[g / 2];
                var weight = 1 / (taken.Chance * (_s.EndShare <= 0 ? 1 : taken.End ? _s.EndShare : 1 - _s.EndShare));
                var line = DecisionRecord.Line(x with { Options = _plans.Select((p, i) => (p.Plan, (double?)null, _entries[i].Take(_deals).Count(e => e["turns"] is not null))).ToList() }, $"{_s.Seed}-{g}", taken.Asked, decks[Me.Value].PlayerName, decks[1 - Me.Value].PlayerName,
                    over is null ? null : over.State.Winner is not { } winner ? 0.5 : winner == Me ? 1 : 0, over?.State.Turn ?? 0, _s.Teacher(taken.End), taken.End ? "strongend" : "strong",
                    _plans.Select((p, i) => (IReadOnlyList<(string, double?)>)[("leaf0", _carried[i].Hand), ("value0", _carried[i].P96), ("search", p.Mean), ("rolls", p.Rollouts)]).ToList(), "other",
                    _entries.Select(plan => (IReadOnlyList<IReadOnlyDictionary<string, object>>)plan.Take(_deals).ToList()).ToList(),
                    new Dictionary<string, object> { ["weight"] = Math.Round(weight, 4), ["picked"] = _s.PerTurn > 0 ? "turn" : "random", ["deals"] = _deals, ["seconds"] = Math.Round(_seconds, 1) });
                shared.Decided(new(g, taken.Asked, taken.End, GameRecordFile.Pack(line + "\n", packed: true), _plans.Count * _deals, _failed, _seconds,
                    !_s.Leaves ? null : GameRecordFile.Pack(string.Concat(_there.Select((at, i) => at is null ? "" : DecisionRecord.Leaf(at, Me, $"{_s.Seed}-{g}", taken.Asked, i, _s.Deals, null, _carried[i].Hand ?? 0, _carried[i].P96, 0) + "\n")), packed: true)));
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Decision {taken.Asked} of game {g} has no line: {ex.GetType().Name}: {ex.Message}");
            }
            finally
            {
                finished();
            }
        }
    }
}
