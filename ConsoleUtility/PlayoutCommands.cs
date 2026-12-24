using System.Diagnostics;
using MTGEngine.Agents;
using MTGEngine.Agents.Evaluation;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;
using MTGEngine.Core;

namespace ConsoleUtility;

/// <summary>
/// <c>playouts rules.jsonl record=FILE.jsonl.gz [leaves=FILE.jsonl.gz] [decks=dsk] [games=1000] [seed=1] [study=2] [share=0.08] [combat=1] [leafshare=0.5] [random=0.05] [parallel=N] [workers=1]</c>:
/// what plans are really worth, for training: quick games by the simple bot, no search in them, and at a few decisions of each (every plan the
/// search would weigh there, <see cref="SearchAgent.Plans"/>) each plan is played to the end <c>study</c> times, all on the same deals of what the player can't see.
/// A decision is a line as the arena's <c>record=</c> writes them, with <c>"source_kind":"study"</c>: an option's mean is the share of its playouts won, n their
/// number, and <c>leaf</c> what the hand-made evaluation made of them after the next turn, where a search's rollout ends. With <c>leaves</c>, a share of the deals
/// (<c>leafshare</c>) leave each plan's position there, and who won from it, in a second file (<see cref="DecisionRecord.Leaf"/>).
/// <para>
/// <c>share</c> is how many of the decisions in main phases and in answer to spells are studied, <c>combat</c> how many of the attacks and blocks, which are few: with every one of them they are about a third of all. Half the time the game goes on with
/// the plan that did best, else with any; and now and then (<c>random</c>) any plan is played at another decision too. The files go on where they end, as the arena's do.
/// </para>
/// <para>
/// <c>short=1</c>: no plan is played further than a rollout goes, to the first decision after the next turn, and the one after it (<c>horizon=1</c>: not that): many more decisions in the
/// time, each told only what the judges make of it (<c>"source_kind":"short"</c>, no mean; <c>leaf</c> by the hand-made evaluation). Then <c>study</c> is 1, <c>share</c> 0.25
/// and every position is kept (<c>leafshare=1</c>) unless they're given. In either form, <c>horizon=2</c> tells of the turn after the next one too (<c>leaf2</c>; in the second file, <c>after</c>), and <c>judge=MODEL.json</c> has a learned judge's word on the same positions beside it (<c>value</c>, <c>value2</c>: <see cref="PolicyModel.Value"/>).
/// Both forms have the judges' word on the position right after the plan is carried out as well (<c>leaf0</c>, <c>value0</c>), which is carried out once more for it, on another deal
/// and with other luck than the playout's: words from the playout itself share its luck, and a model given both trusts them too much. Such a line says <c>"leaf0deal":"other"</c>; with <c>carried=same</c> they are the playout's
/// own (and the line doesn't say), and the simple bot gives things up for costs as it did when such files were made (<c>spared=0</c>). In the second file, <c>after</c> 0 is the playout's own position either way (<see cref="SearchAgent.StudiedPlayout.Carried"/>).
/// </para>
/// </summary>
static class PlayoutCommands
{
    sealed record Played(int Game, int Decisions, int Playouts, double Seconds, double Studying, byte[] Lines, byte[] Leaves, string Error = null);

    static readonly System.Text.Json.JsonSerializerOptions Json = new(System.Text.Json.JsonSerializerDefaults.Web);

    /// <summary>The simple bot, which studies some of its decisions before it makes them.</summary>
    sealed class Student(HeuristicAgent simple, SearchAgent search, Random drawn, int study, int horizon, bool whole, bool elsewhere, PolicyModel judge, double share, double combat, double random, List<StudiedChoice> studied) : IGameDecisionMaker
    {
        /// <summary>Carries out the plan the game goes on with.</summary>
        IDecisionMaker _carrying;
        bool _declaring;
        int _turn;
        public double Seconds { get; private set; }

        public DecisionResponse Decide(GameState state, Decision decision) => (_carrying ?? simple).Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision)
        {
            if (decision is not ChooseAction { Paying: null } choose)
                return Decide(game.State, decision);
            var state = game.State;
            // (An attack or block is still to be declared; anything else chosen before is done.)
            if (!_declaring || state.Turn != _turn)
                (_carrying, _declaring) = (null, false);
            if (!game.CanCopy || choose.Options.Count < 2 || !SearchAgent.KeyStop(state, choose.Player))
                return Decide(state, decision);
            var own = state.ActivePlayer == choose.Player;
            var fighting = state.StackIsEmpty && (own ? state.Step == Step.BeginCombat : state.Step == Step.DeclareAttackers);
            var (take, any) = (drawn.NextDouble() < (fighting ? combat : share), drawn.NextDouble() < random);
            if (!take && !any)
                return Decide(state, decision);
            var plans = search.Plans(game, choose);
            if (plans.Count < 2)
                return Decide(state, decision);
            Plan chosen;
            if (take)
            {
                var clock = Stopwatch.StartNew();
                var prior = simple.Decide(state, decision).Index;
                var playouts = search.Study(game, choose.Player, choose.Options, plans, study, studied.Count, horizon, whole, elsewhere);
                var means = playouts.Select(x => x.Any(p => p.Leaf is not null) ? x.Where(p => p.Leaf is not null).Average(Worth) : (double?)null).ToList();
                // What the judges make of each position the playouts are told of: the plan carried out, after the next turn, and as far as a short one goes.
                var judged = playouts.Select(plan => plan.Select(p => p.Leaf is null ? null : Enumerable.Range(0, horizon + 1).Select(turn => Position(p, turn)).Select(at => new Word(search.Judged(at, state.Turn, choose.Player), judge is null ? null : search.Judged(at, state.Turn, choose.Player, judge.Value))).ToList()).ToList()).ToList();
                var apart = elsewhere ? playouts.Select(plan => plan.Select(p => p.Elsewhere is not { } there ? null : new Word(search.Judged(there, state.Turn, choose.Player), judge is null ? null : search.Judged(there, state.Turn, choose.Player, judge.Value))).ToList()).ToList() : null;
                if (!whole)
                    means = judged.Select(plan => plan.Any(x => x is not null) ? plan.Where(x => x is not null).Average(x => x[^1].Value is { } value ? (x[^1].Hand + value) / 2 : x[^1].Hand) : (double?)null).ToList();
                var best = means.Max() is { } top ? Enumerable.Range(0, plans.Count).Where(i => means[i] == top).ToList() : [];
                var at = best.Count > 0 && drawn.Next(2) == 0 ? best[drawn.Next(best.Count)] : drawn.Next(plans.Count);
                chosen = plans[at];
                studied.Add(new(new(state, choose.Player, choose.Options, plans.Select((p, i) => (p, whole ? means[i] : null, playouts[i].Count(x => x.Leaf is not null))).ToList(), at,
                    plans.FindIndex(p => p.Action == prior && p.Attackers is null && p.Blocks is null) is var found and >= 0 ? found : null, false), playouts, judged, apart));
                Seconds += clock.Elapsed.TotalSeconds;
            }
            else
                chosen = plans[drawn.Next(plans.Count)];
            (_carrying, _turn, _declaring) = (SearchAgent.Carrying(chosen, state.Turn, simple), state.Turn, chosen.Attackers is not null || chosen.Blocks is not null);
            return _carrying.Decide(state, decision);
        }
    }

    /// <summary>1 for a playout won, 0 for one lost, a half for one no one had won by turn 40.</summary>
    static double Worth(SearchAgent.StudiedPlayout x) => x.Won is { } won ? won ? 1 : 0 : 0.5;

    /// <summary>Where a playout stood so many turns past the decision's own; 0, with its plan carried out.</summary>
    static GameState Position(SearchAgent.StudiedPlayout playout, int after) => after == 0 ? playout.Carried : playout.At[after];

    /// <summary>What the hand-made evaluation and a learned judge make of a position.</summary>
    sealed record Word(double Hand, double? Value);

    /// <param name="Judged">For each plan and deal, the judges' words on the plan carried out, after the next turn and those after it; null for a playout that failed.</param>
    /// <param name="Apart">For each plan and deal, their words on the plan carried out on a deal apart; null where that wasn't asked for.</param>
    sealed record StudiedChoice(SearchedDecision Decision, IReadOnlyList<IReadOnlyList<SearchAgent.StudiedPlayout>> Playouts, IReadOnlyList<IReadOnlyList<IReadOnlyList<Word>>> Judged, IReadOnlyList<IReadOnlyList<Word>> Apart);

    public static void Run(string rulesPath, IEnumerable<string> settings)
    {
        settings = settings.ToList();
        var options = settings.Select(x => x.Split('=', 2)).Where(x => x.Length == 2).ToDictionary(x => x[0], x => x[1]);
        int Number(string key, int fallback) => options.TryGetValue(key, out var v) ? int.Parse(v) : fallback;
        double Real(string key, double fallback) => options.TryGetValue(key, out var v) ? double.Parse(v, System.Globalization.CultureInfo.InvariantCulture) : fallback;
        var (format, games, seed, study) = (options.GetValueOrDefault("decks", "dsk"), Number("games", 1000), Number("seed", 1), Number("study", options.GetValueOrDefault("short", "0") != "0" ? 1 : 2));
        var (whole, horizon) = (options.GetValueOrDefault("short", "0") == "0", Math.Max(1, Number("horizon", options.GetValueOrDefault("short", "0") == "0" ? 1 : 2)));
        var (share, combat, leafShare, random) = (Real("share", whole ? 0.08 : 0.25), Real("combat", 1), Real("leafshare", whole ? 0.5 : 1), Real("random", 0.05));
        // (On another box it is in evals/, by its name.)
        var judgeFile = options.GetValueOrDefault("judge");
        var judge = judgeFile is null ? null : PolicyModel.Load(File.Exists(judgeFile) || !Path.IsPathRooted(judgeFile) ? judgeFile : Path.Combine("evals", Path.GetFileName(judgeFile)));
        var elsewhere = options.GetValueOrDefault("carried", "other") switch { "other" => true, "same" => false, var other => throw new ArgumentException($"carried={other}? It is other or same.") };
        // (What the simple bot gives up for a cost, as recordings from before it went by what it pays for were played: off with carried=same, which goes on with those.)
        var spared = Number("spared", elsewhere ? 1 : 0) != 0;
        var wantsLeaves = options.GetValueOrDefault("leaves", "") is not ("" or "0");
        var teacher = $"heuristic,study={study},share={share.ToString(System.Globalization.CultureInfo.InvariantCulture)},combat={combat.ToString(System.Globalization.CultureInfo.InvariantCulture)},random={random.ToString(System.Globalization.CultureInfo.InvariantCulture)}{(whole ? "" : ",short")}{(whole && horizon == 1 ? "" : $",horizon={horizon}")}{(judge is null ? "" : $",judge={Path.GetFileName(judgeFile)}")},carried{(elsewhere ? "=other" : "")}{(spared ? ",spared" : "")}";
        var lists = NetDecks.Load(rulesPath, "decks").Where(x => x.Format == format && x.Playable).Select(x => x.Deck).ToList();
        var model = new DeckModel(lists);
        var decks = ArenaCommands.DeckPairs(rulesPath, format, true, seed, games);

        Played PlayOne(int g)
        {
            var own = seed + g;
            var studied = new List<StudiedChoice>();
            Student Make(int s) => new(new HeuristicAgent(s, spared: spared), new SearchAgent(new HeuristicAgent(s, spared: spared), new SearchOptions(Seed: s, Parallelism: 1, RolloutPolicy: r => new HeuristicAgent(r, spared: spared), HoldTricks: true, HoldInstants: true, Decks: model)),
                new Random(s ^ 0x3c6ef372), study, horizon, whole, elsewhere, judge, share, combat, random, studied);
            Student[] players = [Make(own), Make(own + 500_000_000)];
            var clock = Stopwatch.StartNew();
            var game = Game.Start(decks[g], players, own, mulligans: true);
            try
            {
                game.Run(maxTurns: 40);
            }
            catch (Exception ex)
            {
                return new(g, 0, 0, clock.Elapsed.TotalSeconds, 0, null, null, $"{ex.GetType().Name}: {ex.Message.Split('\n')[0]}");
            }
            var leaves = new System.Text.StringBuilder();
            var drawn = new Random(own ^ 0x1b873593);
            var lines = new System.Text.StringBuilder();
            foreach (var ((decision, playouts, judged, apart), d) in studied.Select((x, d) => (x, d)))
            {
                var me = decision.Player;
                var name = $"{seed}-{g}";
                lines.Append(DecisionRecord.Line(decision, name, d, decks[g][me.Value].PlayerName, decks[g][1 - me.Value].PlayerName, game.State.Winner is not { } winner ? 0.5 : winner == me ? 1 : 0, game.State.Turn, teacher,
                    kind: whole ? "study" : "short", words: judged.Select((x, plan) => Words(x, apart?[plan])).ToList(), carriedOn: elsewhere ? "other" : null)).Append('\n');
                if (wantsLeaves)
                    // (Whole deals, every plan of the decision: they are to be held against each other.)
                    for (var deal = 0; deal < study; deal++)
                        if (drawn.NextDouble() < leafShare && playouts.All(x => x[deal].Leaf is not null))
                            for (var plan = 0; plan < playouts.Count; plan++)
                                for (var turn = 0; turn <= horizon; turn++)
                                {
                                    var (playout, word) = (playouts[plan][deal], judged[plan][deal][turn]);
                                    leaves.Append(DecisionRecord.Leaf(Position(playout, turn), me, name, d, plan, deal, !whole && !Position(playout, turn).Over ? null : Worth(playout), word.Hand, word.Value, turn)).Append('\n');
                                }
            }
            return new(g, studied.Count, studied.Sum(x => x.Playouts.Sum(p => p.Count)), clock.Elapsed.TotalSeconds, players.Sum(x => x.Seconds),
                lines.Length > 0 ? GameRecordFile.Pack(lines.ToString(), packed: true) : null, leaves.Length > 0 ? GameRecordFile.Pack(leaves.ToString(), packed: true) : null);
        }

        // The judges' words on a plan, each the mean of its deals.
        IReadOnlyList<(string, double?)> Words(IReadOnlyList<IReadOnlyList<Word>> deals, IReadOnlyList<Word> apart)
        {
            var played = deals.Where(x => x is not null).ToList();
            IEnumerable<Word> At(int at) => at == 0 && apart is not null ? apart.Where(x => x is not null) : played.Select(x => x[at]);
            return Enumerable.Range(0, horizon + 1).SelectMany(at =>
            {
                var name = at == 1 ? "" : $"{at}";
                (string, double?)[] words = [("leaf" + name, At(at).Select(x => (double?)x.Hand).Average()), ("value" + name, At(at).Select(x => x.Value).Average())];
                return judge is null ? words[..1] : words;
            }).ToList();
        }

        // play=0-7,12: a box's share (ArenaWorkers), a line for each game.
        if (options.TryGetValue("play", out var only))
        {
            Parallel.ForEach(ArenaWorkers.ParseGames(only).Where(g => g >= 0 && g < games).ToList(), new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Number("parallel", 4)) },
                g => Console.WriteLine("PLAYED " + System.Text.Json.JsonSerializer.Serialize(PlayOne(g), Json)));
            return;
        }

        var queue = new ArenaWorkers.GameQueue(games);
        using var records = new GameRecordFile(options.GetValueOrDefault("record") ?? throw new ArgumentException("record=FILE says where the decisions go."), seed);
        using var leafFile = wantsLeaves ? new GameRecordFile(options["leaves"], seed) : null;
        foreach (var (g, known) in records.Before)
            if (known.Teacher != teacher)
                throw new ArgumentException($"{options["record"]} is another run's ({known.Teacher}, not {teacher}). Give this one a file of its own.");
            else if (g < games)
                queue.Skip(g);
        if (records.Before.Count > 0)
            Console.Error.WriteLine($"Going on with {options["record"]}: {records.Before.Count} games there.");
        var here = Number("parallel", Math.Max(1, Environment.ProcessorCount / 2));
        RunLog.Start("playouts", new { why = options.GetValueOrDefault("why"), games, seed, study, horizon, whole, judge = judgeFile, share, combat, leafShare, random, decks = format, parallel = here, workers = options.GetValueOrDefault("workers", "0"), settings = options });
        var clock = Stopwatch.StartNew();
        var (done, decisions, playouts, seconds, studying) = (0, 0L, 0L, 0.0, 0.0);
        var errors = new Dictionary<string, int>();
        var gate = new object();
        void Record(Played x)
        {
            if (!queue.Finish(x.Game))
                return;
            lock (gate)
            {
                (done, decisions, playouts, seconds, studying) = (done + 1, decisions + x.Decisions, playouts + x.Playouts, seconds + x.Seconds, studying + x.Studying);
                if (x.Error is not null)
                    errors[x.Error] = errors.GetValueOrDefault(x.Error) + 1;
                // (The leaves first: a game is done once its decisions are there. Played again after a stop between the two, its leaves are there already.)
                if (x.Leaves is not null && !leafFile.Before.ContainsKey(x.Game))
                    leafFile.Add(x.Leaves);
                if (x.Lines is not null)
                    records.Add(x.Lines);
                if (done % 100 == 0)
                {
                    Console.Error.WriteLine($"[{clock.Elapsed.TotalMinutes:F1} min] {done:N0} games, {decisions:N0} decisions, {playouts:N0} playouts");
                    RunLog.Current?.Event("progress", new { done, games, decisions, playouts });
                }
            }
        }
        void PlayHere(int threads) => Parallel.For(0, threads, new ParallelOptions { MaxDegreeOfParallelism = threads }, _ =>
        {
            while (queue.TryTake(out var g))
            {
                Record(PlayOne(g));
                queue.Release([g]);
            }
        });
        if (options.GetValueOrDefault("workers", "0") is "0" or "")
            PlayHere(Math.Max(1, here));
        else
        {
            var passed = settings.Where(x => x.Split('=', 2)[0] is not ("workers" or "fill" or "parallel" or "record" or "leaves" or "play" or "why")).Concat(wantsLeaves ? ["leaves=1"] : []).ToList();
            ArenaWorkers.Run(options["workers"], rulesPath, new ArenaWorkers.Work("playouts", "play", passed, judge is null ? [] : [$"playouts,eval={judgeFile}"], (line, _) =>
            {
                if (!line.StartsWith("PLAYED ") || System.Text.Json.JsonSerializer.Deserialize<Played>(line[7..], Json) is not { } result)
                    return null;
                Record(result);
                return result.Game;
            }, Rounds: Number("rounds", 12), Fill: Real("fill", 0.5), Jobs: options["record"] + ".jobs"), Math.Max(0, here), queue, CancellationToken.None).Wait();
            if (!queue.AllDone)
                PlayHere(Math.Max(1, here));
        }
        var summary = $"{done:N0} games, {decisions:N0} decisions studied, {playouts:N0} playouts in {clock.Elapsed.TotalMinutes:N1} min; on one thread {playouts / Math.Max(0.01, seconds):N2} playouts and {decisions / Math.Max(0.01, seconds):N2} decisions a second ({studying / Math.Max(0.01, seconds):P0} of the time in playouts); "
            + $"{records.Bytes / 1024.0 / Math.Max(1, decisions):N2} KB a decision{(leafFile is null ? "" : $", leaves {leafFile.Bytes / 1024.0 / Math.Max(1, decisions):N2} KB a decision")}";
        Console.WriteLine(summary);
        foreach (var (error, times) in errors.OrderByDescending(x => x.Value))
            Console.WriteLine($"  threw {times}×: {error}");
        RunLog.Current?.Event("end", new { summary, minutes = Math.Round(clock.Elapsed.TotalMinutes, 1), decisions, playouts });
    }
}
