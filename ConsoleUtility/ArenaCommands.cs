using System.Diagnostics;
using MTGEngine.Agents;
using MTGEngine.Agents.Evaluation;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;
using MTGEngine.Core;

namespace ConsoleUtility;

/// <summary>
/// <c>arena rules.jsonl [a=search] [b=random] [pairs=20] [seed=1] [rollouts=24] [horizon=1] [combat=1] [maxturns=40] [coherent=1] [parallel=4]</c>:
/// agent A against agent B over random corpus deck pairs. Each pair is played twice, each agent taking each deck once
/// and each seat once, so neither a better deck nor going first favours either side. Agents:
/// <list type="bullet">
/// <item><c>random</c>: <see cref="RandomAgent"/>.</item>
/// <item><c>heuristic</c>: <see cref="HeuristicAgent"/>.</item>
/// <item><c>search</c>: <see cref="SearchAgent"/> with heuristic rollouts and a heuristic fallback.</item>
/// <item><c>search-random</c>: <see cref="SearchAgent"/> with random rollouts and a random fallback.</item>
/// <item><c>tree</c>: <see cref="TreeSearchAgent"/> with heuristic rollouts and fallback (<c>iterations</c>, <c>explore</c>; the rollout budget by default).</item>
/// </list>
/// An agent can carry settings of its own, overriding the arena-wide ones: <c>search,eval=fit.json,rollouts=96,horizon=2</c>
/// (<c>eval</c>: weights saved by evalcheck; <c>targets</c>, <c>candidates</c>, <c>combat</c>, <c>prune</c>, <c>prior</c>, <c>keystops</c>; <c>fetch=0</c>: the heuristic agent ignores what a fetch land finds; <c>animate=0</c>: it animates creature lands only at random; <c>ramp=0</c>: it never activates a mana ability payment doesn't use (Lotus Petal, Gaea's Cradle); <c>reanimate=0</c>: it casts Exhume with nothing to return; <c>read=0</c>: the search knows the opponent's decklist, a cheat (by default it guesses their deck from the format's playable lists and the cards it has seen; with no lists for the format, it knows it); <c>threads</c>: how many of a search's rollouts run at once (all the cores by default); <c>extra</c>: the heuristic
/// agent's chance of attacking with a creature its plan leaves out).
/// With <c>decks=premodern</c> (a folder under <c>decks/</c>), each pair is two playable tournament decks of different
/// archetypes. Otherwise decks are two-color and castable (<see cref="CorpusDecks.Coherent"/>) unless <c>coherent=0</c>. A game still going at
/// <c>maxturns</c> is drawn; the score counts a draw as half a win. With <c>stop=1</c> the arena stops starting games once
/// the deck pairs say which agent is better at 99% (pairs finished early are a little more likely to be quick games). <c>parallel</c> games are played at once: each is seeded
/// on its own, so the results are those of playing them one by one.
/// </summary>
static class ArenaCommands
{
    public static void Run(string rulesPath, IEnumerable<string> settings)
    {
        var options = settings.Select(x => x.Split('=', 2)).Where(x => x.Length == 2).ToDictionary(x => x[0], x => x[1]);
        string Text(string key, string fallback) => options.GetValueOrDefault(key, fallback);
        int Number(string key, int fallback) => int.TryParse(options.GetValueOrDefault(key), out var value) ? value : fallback;
        var (a, b) = (Text("a", "search"), Text("b", "random"));
        var pairs = Number("pairs", 20);
        var seed = Number("seed", 1);
        var maxTurns = Number("maxturns", 40);
        var search = new SearchOptions(Rollouts: Number("rollouts", 24), Horizon: Number("horizon", 1), Combat: Number("combat", 1) != 0);

        var evaluators = new Dictionary<string, BoardEvaluator>();
        // The decks a search guesses the opponent's from: the format's playable lists (none: it knows the opponent's).
        var deckModel = new Lazy<DeckModel>(() =>
            Text("decks", "") is { Length: > 0 } format && Directory.Exists("decks")
            && NetDecks.Load(rulesPath, "decks").Where(x => x.Format == format && x.Playable).Select(x => x.Deck).ToList() is { Count: > 0 } lists
                ? new DeckModel(lists)
                : null);
        IDecisionMaker Make(string spec, int agentSeed)
        {
            // kind[,setting=value...]: settings override the arena-wide ones for this agent alone.
            var parts = spec.Split(',');
            var own = parts.Skip(1).Select(x => x.Split('=', 2)).ToDictionary(x => x[0], x => x.ElementAtOrDefault(1) ?? "");
            double Real(string key, double fallback) => own.TryGetValue(key, out var v) ? double.Parse(v, System.Globalization.CultureInfo.InvariantCulture) : fallback;
            int Whole(string key, int fallback) => own.TryGetValue(key, out var v) ? int.Parse(v) : fallback;
            var heuristic = (int s) => new HeuristicAgent(s, instantChance: Real("instants", 0.25), abilityChance: Real("abilities", 0.08), extraAttackerChance: Real("extra", 0.1), castByRole: Whole("roles", 1) != 0, yesChance: Real("yes", 1), chooseLands: Whole("lands", 1) != 0, abilitiesByRole: Whole("abilityroles", 1) != 0, mulligan: Whole("mulligan", 1) != 0, fetchLands: Whole("fetch", 1) != 0, animateLands: Whole("animate", 1) != 0, ramp: Whole("ramp", 1) != 0, skipEmptyReanimation: Whole("reanimate", 1) != 0);
            var options = search with
            {
                Seed = agentSeed,
                Rollouts = Whole("rollouts", search.Rollouts),
                Horizon = Whole("horizon", search.Horizon),
                Combat = Whole("combat", search.Combat ? 1 : 0) != 0,
                TargetOptions = Whole("targets", search.TargetOptions),
                MaxCandidates = Whole("candidates", search.MaxCandidates),
                Prune = Whole("prune", search.Prune ? 1 : 0) != 0,
                PriorMargin = Real("prior", search.PriorMargin),
                KeyStops = Whole("keystops", search.KeyStops ? 1 : 0) != 0,
                Evaluator = own.TryGetValue("eval", out var path) ? Evaluator(path) : null,
                Decks = Whole("read", 1) != 0 ? deckModel.Value : null,
                Parallelism = own.TryGetValue("threads", out var threads) ? int.Parse(threads) : search.Parallelism,
            };
            return parts[0] switch
            {
                "random" => new RandomAgent(agentSeed),
                "heuristic" => heuristic(agentSeed),
                "search" => new SearchAgent(heuristic(agentSeed), options with { RolloutPolicy = s => heuristic(s) }),
                "search-random" => new SearchAgent(new RandomAgent(agentSeed), options),
                "tree" => new TreeSearchAgent(heuristic(agentSeed), new TreeSearchOptions(
                    Iterations: Whole("iterations", options.Rollouts), Horizon: options.Horizon, Exploration: Real("explore", 0.5), OpponentLevels: Whole("opplevels", 1) != 0,
                    TargetOptions: options.TargetOptions, MaxCandidates: options.MaxCandidates, Seed: agentSeed, Evaluator: options.Evaluator,
                    RolloutPolicy: s => heuristic(s))),
                _ => throw new ArgumentException($"unknown agent {parts[0]}: random, heuristic, search or search-random"),
            };
        }

        BoardEvaluator Evaluator(string path)
        {
            lock (evaluators)
                return evaluators.TryGetValue(path, out var known) ? known : evaluators[path] = BoardEvaluator.Default.WithJson(File.ReadAllText(path));
        }

        var deckPairs = DeckPairs(rulesPath, options.GetValueOrDefault("decks"), Number("coherent", 1) != 0, seed, pairs);
        var clock = Stopwatch.StartNew();
        // Game 2p has agent A going first with deck A; game 2p + 1 has agent B going first with deck A.
        var played = new (string Outcome, int Turn, SearchStats Stats)[pairs * 2];
        var errors = new System.Collections.Concurrent.ConcurrentBag<string>();
        // With stop=1, no more games start once the pairs one side took say who's better at 99% (and at least ten were
        // taken): a clear result needs far fewer pairs than a close one. The stricter interval pays for looking often.
        var stopEarly = Number("stop", 0) != 0;
        var stoppedAt = 0;
        using var stop = new CancellationTokenSource();
        // Games are handed out in order, to this machine's threads and (workers=1) to the bot workers' batches alike.
        var queue = new ArenaWorkers.GameQueue(pairs * 2);

        GameResult Play(int g)
        {
            var pairSeed = seed + g / 2;
            var aFirst = g % 2 == 0;
            var agentA = Make(a, pairSeed * 2 + 1);
            var agentB = Make(b, pairSeed * 2 + 2);
            IDecisionMaker[] agents = aFirst ? [agentA, agentB] : [agentB, agentA];
            var seatA = new PlayerId(aFirst ? 0 : 1);
            var game = Game.Start(deckPairs[g / 2], agents, pairSeed, mulligans: Number("mulligans", 1) != 0);
            string outcome, error = null;
            try
            {
                game.Run(maxTurns);
                outcome = game.State.Winner == seatA ? "won" : game.State.Winner is null ? "drew" : "lost";
            }
            catch (Exception ex)
            {
                outcome = $"threw ({ex.GetType().Name})";
                // The type and the message's first two clauses (for a runaway turn, what was activated most): enough to find the bug, no game log.
                error = $"{ex.GetType().Name}: {string.Join(";", ex.Message.Split((char)10)[0].Split(';').Take(2))}";
                if (Number("verbose", 0) != 0)
                    Console.WriteLine($"game {g}: {ex.Message}{(char)10}{string.Join((char)10, (ex.StackTrace ?? "").Split((char)10).Take(6))}");
            }
            var stats = new SearchStats();
            foreach (var searched in new[] { agentA, agentB }.Select(x => x switch { SearchAgent s => s.Stats, TreeSearchAgent s => s.Stats, _ => null }).OfType<SearchStats>())
            {
                stats.Searched += searched.Searched;
                stats.Seconds += searched.Seconds;
                stats.Rollouts += searched.Rollouts;
                stats.FailedRollouts += searched.FailedRollouts;
            }
            return new GameResult(g, outcome, game.State.Turn, stats.Searched, stats.Seconds, stats.Rollouts, stats.FailedRollouts, error);
        }

        void Record(GameResult result, string where)
        {
            var g = result.Game;
            // A game played twice (a straggler's copy, ArenaWorkers) counts once.
            if (!queue.Finish(g))
                return;
            if (result.Error is not null)
                errors.Add(result.Error);
            played[g] = (result.Outcome, result.Turn, new SearchStats { Searched = result.Searched, Seconds = result.Seconds, Rollouts = result.Rollouts, FailedRollouts = result.FailedRollouts });
            // Progress on stderr: a game still running long after the rest is a loop to look at, and results so far survive a stopped run.
            Console.Error.WriteLine($"[{clock.Elapsed.TotalMinutes:F1} min] game {g + 1} ({deckPairs[g / 2][g % 2].PlayerName} for A, {(g % 2 == 0 ? "first" : "second")}){where}: {result.Outcome} on turn {result.Turn}");
            if (stopEarly)
                lock (played)
                {
                    var (sweptBy, sweptOf) = (0, 0);
                    for (var p = 0; p < pairs; p++)
                        if (played[2 * p].Outcome is { } first && played[2 * p + 1].Outcome is { } second)
                        {
                            var won = (first == "won" ? 1 : first == "drew" ? 0.5 : 0) + (second == "won" ? 1 : second == "drew" ? 0.5 : 0);
                            if (won == 2) { sweptBy++; sweptOf++; }
                            else if (won == 0) sweptOf++;
                        }
                    var (low99, high99) = Wilson(sweptBy, sweptOf, 2.576);
                    if (sweptOf >= 10 && (low99 > 0.5 || high99 < 0.5) && !stop.IsCancellationRequested)
                    {
                        stoppedAt = sweptOf;
                        stop.Cancel();
                    }
                }
        }

        // games=0-7,12: a worker's share (ArenaWorkers): play only those, one result line each, and no summary.
        if (options.TryGetValue("games", out var only))
        {
            var chosen = ArenaWorkers.ParseGames(only).Where(g => g >= 0 && g < pairs * 2).ToList();
            Parallel.ForEach(chosen, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Number("parallel", 4)) },
                g => Console.WriteLine(ArenaWorkers.Line(Play(g))));
            return;
        }

        var remote = Text("workers", "0") is "0" or ""
            ? Task.CompletedTask
            : ArenaWorkers.Run(Text("workers", "1"), rulesPath, settings, a, b, queue, result => Record(result, " remotely"), stop.Token);
        void PlayHere(int threads) => Parallel.For(0, threads, _ =>
        {
            // Once the queue is empty, a worker's failed batch may still come back to it: wait for the workers to finish.
            while (!stop.IsCancellationRequested)
                if (queue.TryTake(out var g))
                {
                    Record(Play(g), "");
                    queue.Release([g]);
                }
                else if (remote.IsCompleted)
                    break;
                else
                    Thread.Sleep(1000);
        });
        // parallel=0 leaves the games to the workers while this machine does something else, unless they all give up.
        PlayHere(Number("parallel", 4));
        remote.Wait();
        if (!queue.AllDone && !stop.IsCancellationRequested)
            PlayHere(Math.Max(1, Environment.ProcessorCount / 4));

        int wins = 0, losses = 0, draws = 0, failed = 0, sweeps = 0, swept = 0, splits = 0;
        // A's points by the deck it played: game 2p has A on deck 0 of pair p, game 2p + 1 on deck 1.
        var byDeck = new Dictionary<string, (double Points, int Games)>();
        var total = new SearchStats();
        var unfinished = 0;
        for (var p = 0; p < pairs; p++)
        {
            if (played[2 * p].Outcome is null || played[2 * p + 1].Outcome is null)
            {
                unfinished++;
                continue;
            }
            var line = $"pair {p + 1,3} ({deckPairs[p][0].PlayerName} / {deckPairs[p][1].PlayerName}):";
            var points = 0.0;
            foreach (var g in new[] { 2 * p, 2 * p + 1 })
            {
                var (outcome, turn, stats) = played[g];
                switch (outcome)
                {
                    case "won": wins++; points += 1; break;
                    case "lost": losses++; break;
                    case "drew": draws++; points += 0.5; break;
                    default: failed++; break;
                }
                var deckName = deckPairs[p][g % 2].PlayerName;
                var (deckPoints, deckGames) = byDeck.GetValueOrDefault(deckName);
                byDeck[deckName] = (deckPoints + (outcome == "won" ? 1 : outcome == "drew" ? 0.5 : 0), deckGames + 1);
                total.Searched += stats.Searched;
                total.Seconds += stats.Seconds;
                total.Rollouts += stats.Rollouts;
                total.FailedRollouts += stats.FailedRollouts;
                line += $"  A {(g % 2 == 0 ? "first" : "second")} {outcome} on turn {turn}";
            }
            if (points == 2)
                sweeps++;
            else if (points == 0)
                swept++;
            else
                splits++;
            Console.WriteLine(line);
        }

        var games = wins + losses + draws;
        var decided = wins + losses;
        var (low, high) = Wilson(wins, decided);
        Console.WriteLine($"A = {a} against B = {b}{(a.StartsWith("search") || b.StartsWith("search") ? $" (rollouts {search.Rollouts}, horizon {search.Horizon}, combat plans {(search.Combat ? "on" : "off")})" : "")}, {pairs * 2} games to turn {maxTurns}:");
        if (unfinished > 0)
            Console.WriteLine($"  Stopped early: {stoppedAt} pairs one side took settled it at 99%; {unfinished} pairs not played or not finished.");
        Console.WriteLine($"  A won {wins}, lost {losses}, drew {draws}; {failed} threw.");
        // A pair is both agents playing both decks: winning both is an edge the decks didn't give; a split is the decks deciding.
        var (pairLow, pairHigh) = Wilson(sweeps, sweeps + swept);
        Console.WriteLine($"  Deck pairs: A won both {sweeps}, B won both {swept}, split {splits}; A took {(sweeps + swept == 0 ? 0 : sweeps / (double)(sweeps + swept)):P1} of the pairs one side took (95% interval {pairLow:P1} to {pairHigh:P1}).");
        Console.WriteLine($"  Score {(games == 0 ? 0 : (wins + draws / 2.0) / games):P1} (draws half); decided games won {(decided == 0 ? 0 : wins / (double)decided):P1} (95% interval {low:P1} to {high:P1}).");
        if (total.Searched > 0)
            Console.WriteLine($"  {total.Searched:N0} searched decisions, {total.Seconds / total.Searched * 1000:N0} ms each; {total.Rollouts:N0} rollouts, {total.FailedRollouts:N0} failed.");
        if (byDeck.Count <= 60)
            Console.WriteLine("  A's score by the deck A played: " + string.Join("; ", byDeck.OrderByDescending(x => x.Value.Points / x.Value.Games).Select(x => $"{x.Key} {x.Value.Points / x.Value.Games:P0} of {x.Value.Games}")));
        foreach (var error in errors.GroupBy(x => x).OrderByDescending(x => x.Count()))
            Console.WriteLine($"  threw {error.Count()}×: {error.Key}");
        Console.WriteLine($"  {clock.Elapsed.TotalMinutes:N1} min");
    }

    /// <summary>
    /// The decks for each pair: two playable tournament decks of different archetypes from <c>decks/&lt;format&gt;</c> when
    /// <paramref name="format"/> is given (see <see cref="NetDecks"/>), else random corpus decks.
    /// </summary>
    internal static Deck[][] DeckPairs(string rulesPath, string format, bool coherent, int seed, int pairs)
    {
        if (format is null)
        {
            var corpus = new CorpusDecks(rulesPath);
            return Enumerable.Range(0, pairs).Select(p => coherent ? corpus.Coherent(seed + p) : corpus.For(seed + p)).ToArray();
        }
        var playable = NetDecks.Load(rulesPath, "decks").Where(x => x.Format == format && x.Playable).ToList();
        Console.WriteLine($"{playable.Count} playable {format} decks in {playable.Select(x => x.Archetype).Distinct().Count()} archetypes");
        return Enumerable.Range(0, pairs).Select(p =>
        {
            var rng = new Random(seed + p);
            var first = playable[rng.Next(playable.Count)];
            var others = playable.Where(x => x.Archetype != first.Archetype).ToList();
            var second = others[rng.Next(others.Count)];
            return new[] { first.Deck, second.Deck };
        }).ToArray();
    }

    /// <summary>The Wilson score interval for a proportion, at 95%.</summary>
    static (double Low, double High) Wilson(int successes, int trials, double Z = 1.96)
    {
        if (trials == 0)
            return (0, 1);
        var p = successes / (double)trials;
        var denominator = 1 + Z * Z / trials;
        var centre = (p + Z * Z / (2 * trials)) / denominator;
        var half = Z * Math.Sqrt(p * (1 - p) / trials + Z * Z / (4.0 * trials * trials)) / denominator;
        return (centre - half, centre + half);
    }
}

/// <summary>One arena game's result, as a worker reports it.</summary>
sealed record GameResult(int Game, string Outcome, int Turn, int Searched, double Seconds, int Rollouts, int FailedRollouts, string Error);
