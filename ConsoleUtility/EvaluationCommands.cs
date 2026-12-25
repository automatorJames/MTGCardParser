using System.Collections.Concurrent;
using System.Diagnostics;
using MTGEngine.Agents;
using MTGEngine.Agents.Evaluation;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;
using MTGEngine.Core;

namespace ConsoleUtility;

/// <summary>
/// <c>evalcheck rules.jsonl [games=1000] [seed=1] [agent=heuristic] [coherent=1] [decks=premodern] [parallel=N] [workers=1] [out=weights.json]</c>: how well the board
/// evaluation predicts who wins. Plays corpus games between two agents of a kind (<c>random</c>, <c>heuristic</c>, or <c>search</c>
/// with the default options: slow, so set <c>parallel</c> to a few games at once, each searching in parallel), takes
/// the position at the first decision of each turn (where a rollout's horizon ends), and asks each evaluator, for each
/// player, whether that player will win: accuracy, log loss at the best scale, and accuracy by stage of the game. Compares
/// the standard evaluator with life alone and with each term left out, and with weights fitted to half the games
/// (logistic regression) and tested on the other half. With <c>out</c>, weights fitted to all the games are saved for
/// <see cref="BoardEvaluator.WithJson"/> (the arena's <c>eval=</c>).
/// <para>
/// Each position is taken from both players' sides, so the fit is symmetric and needs no term for whose turn it is.
/// The games say what a position is worth when both sides play like the agent: the heuristic agent's games are nearer
/// the search's own than random ones.
/// </para>
/// <para>
/// With <c>workers=1</c>, the games are played on the arena's pool (<see cref="ArenaWorkers"/>): this machine and every
/// bot worker take batches from one queue, play them as <c>evalcheck … play=0-7,12</c>, and print each game's positions
/// (<see cref="Position"/>: features, role, outcome), which are analysed here once all are in. The games are seeded on
/// their own, so the result is the same wherever they're played.
/// </para>
/// </summary>
static class EvaluationCommands
{
    /// <summary>
    /// A position from one player's side, as the analysis needs it: the evaluation's features, the matchup role, and the
    /// game's outcome there if it's over. Everything the evaluators score is worked out from these, so positions can be
    /// played anywhere and sent back (a box in the pool prints them, ArenaWorkers).
    /// </summary>
    sealed record Position(int Game, int Turn, int Player, bool Won, double[] Features, double Role, double? Outcome, double[] Rich = null, double? Value = null, List<PositionCards.Entry> Cards = null);

    /// <summary>One game's part: whether it threw, whether someone won, and the positions (none unless someone won).</summary>
    /// <param name="Studies">With <c>study</c>: the decisions studied, a line of JSON each, packed (<see cref="GameRecordFile"/>); null for none.</param>
    sealed record FitGame(int Game, bool Threw, bool Decided, List<Position> Positions, byte[] Studies = null);

    static readonly System.Text.Json.JsonSerializerOptions Json = new(System.Text.Json.JsonSerializerDefaults.Web);

    /// <summary>
    /// Plays as the inner agent and notes positions: the first decision of each turn (by either sampler of the game), or,
    /// with <c>every</c>, each decision a search made, with the search's estimate of the decider's chance to win
    /// (<see cref="SearchAgent.LastValue"/>). A searching agent is handed the game.
    /// </summary>
    sealed class Sampler(IDecisionMaker inner, List<Noted> samples, bool every, int replays = 0, int seed = 0, int study = 0, double share = 0.1, List<string> studies = null, string name = null, string teacher = null) : IGameDecisionMaker
    {
        readonly Random _drawn = new(seed);

        /// <summary>
        /// The share of the games the player choosing wins from here, the hidden cards dealt again and both sides played by the simple
        /// bot to the end: what a judge of the position is after, where one game's winner is that and luck. Null if few were decided.
        /// </summary>
        double? Replayed(Game game, PlayerId me)
        {
            var (won, decided) = (0, 0);
            for (var i = 0; i < replays; i++)
            {
                var own = unchecked(seed * 31 + game.State.Turn * 1000003 + i * 15485863);
                var copy = game.Copy(game.State.Players.Select(p => (IDecisionMaker)new HeuristicAgent(own + 7919 * (p.Id.Value + 1))).ToList(), seed: own,
                    state: HiddenInformation.Redeal(game.State, me, new Random(own)));
                try
                {
                    copy.Continue(maxTurns: 40);
                }
                catch (Exception)
                {
                    continue;
                }
                if (copy.State.Winner is { } winner)
                    (won, decided) = (won + (winner == me ? 1 : 0), decided + 1);
            }
            return decided * 2 > replays ? (double)won / decided : null;
        }

        void Note(GameState state)
        {
            if (every)
                return;
            lock (samples)
                if (samples.Count == 0 || samples[^1].Turn != state.Turn)
                    samples.Add(new Noted(state, state.Turn, null, null));
        }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Note(state);
            return inner.Decide(state, decision);
        }

        public DecisionResponse Decide(Game game, Decision decision)
        {
            if (replays > 0)
            {
                // The first choice of an action in every fourth turn, from a turn that differs by game.
                if (decision is ChooseAction first && (game.State.Turn + seed) % 4 == 0 && (samples.Count == 0 || samples[^1].Turn != game.State.Turn)
                    && Replayed(game, first.Player) is { } share)
                    samples.Add(new Noted(game.State, game.State.Turn, first.Player, share));
                return inner is IGameDecisionMaker knowing ? knowing.Decide(game, decision) : inner.Decide(game.State, decision);
            }
            // study=48: now and then a searched decision's plans are each played to the end that many times.
            if (study > 0 && inner is SearchAgent studying)
            {
                studying.StudyDepth = StudyDepth;
                (studying.StudyPlayouts, studying.Studied) = (_drawn.NextDouble() < share ? study : 0, null);
                if (StudyAsked is { } asked)
                    studying.StudyPolicy ??= new LearnedPolicy(asked, StudyHeard);
                if (StudyStrong is { } strong)
                    (studying.StrongPlayer, studying.StrongPlayouts) = (strong.Player, strong.Playouts);
                var chosen = studying.Decide(game, decision);
                if (studying.Studied is { } studied)
                    studies.Add(Studied(seed, name, teacher, studied, studying.LastSearch));
                return chosen;
            }
            Note(game.State);
            if (inner is not IGameDecisionMaker searching)
                return inner.Decide(game.State, decision);
            var (state, searched) = (game.State, (inner as SearchAgent)?.Stats.Searched);
            var response = searching.Decide(game, decision);
            if (every && inner is SearchAgent search && search.Stats.Searched != searched && search.LastValue is { } value && decision is ChooseAction choose)
                lock (samples)
                    samples.Add(new Noted(state, state.Turn, choose.Player, Math.Clamp(value, 0, 1)));
            return response;
        }
    }

    /// <summary>How many turns' ends a study keeps (<c>depth=6</c>), and a model that judges each beside the standard evaluation (<c>leaf=model.json</c>). Deeper than 3, a playout has <c>later</c> too: the positions two and three turns on, as it has the one after the next turn.</summary>
    static int StudyDepth = 3;
    static BoardEvaluator StudyJudge;
    /// <summary>Of how many deals the positions themselves are kept (<c>whole=8</c>; all of them by default): a position is large, a judge's number small.</summary>
    static int StudyWhole = int.MaxValue;
    /// <summary>A learned policy whose value of each is kept too (<c>value=model.json</c>).</summary>
    static PolicyModel StudyValue;
    /// <summary>And another's (<c>also=model.json</c>), to hold two trainings against each other on the same playouts.</summary>
    static PolicyModel StudyAlso;
    /// <summary>The learned judge that policy hears (<c>heard=model.json</c>).</summary>
    static PolicyModel StudyHeard;

    /// <summary>A policy asked what it makes of each plan (<c>asked=model.json</c>).</summary>
    static PolicyModel StudyAsked;

    /// <summary>
    /// <c>strong=8</c>: every plan of a studied decision is played on so many times by the search bot on both sides too (<c>strongrolls=8</c> rollouts), on the study's first
    /// deals; and <c>strongmore=24</c> times those plans that any of four ways to choose picks, where they pick differently: today's judge (the evaluation after the
    /// next turn), half the second judge a turn later, half the policy's value after the next turn with the evaluation a turn later, and what the simple bot's
    /// playouts come to. They pick by the deals from the <c>strongmore</c>th on (<c>picks</c> in the line), which the strong playouts don't use.
    /// Of the decisions where all four pick the same, only a share is played on so (<c>strongagree=0.5</c>; all by default), and stands for the rest (<c>weight</c> in the line).
    /// <c>strongcap=300</c>: a decision whose strong playouts would take more than so many seconds of one thread, by what its simple ones took (<see cref="Dearer"/>), gets
    /// fewer of each plan in proportion, two at least. None is left out and what they come to has no say in it: such a decision is only told less exactly.
    /// </summary>
    sealed record Strong(Func<int, IDecisionMaker> Player, int Times, int More, double Agree, double Cap = 0)
    {
        /// <summary>How many simple playouts one by the search bot takes the time of: 33 in the middle of the first twenty decisions, 8 to 140.</summary>
        const double Dearer = 33;

        public IReadOnlyList<int> Playouts(SearchAgent.StudiedDecision x)
        {
            var picks = Picks(x, More).Distinct().ToList();
            // (By a draw of the decision's own, the same whenever it's studied.)
            if (picks.Count == 1 && new Random(x.State.NextObjectId * 7919 + x.State.Turn * 104729 + x.Playouts.Sum(p => p.Count(y => y.Won == true))).NextDouble() >= Agree)
                return null;
            var times = Enumerable.Range(0, x.Plans.Count).Select(p => picks.Count > 1 && picks.Contains(p) ? Math.Max(Times, More) : Times).ToList();
            var cost = times.Select((n, p) => n * Dearer * x.Playouts[p].Average(y => y.Seconds)).Sum();
            return Cap > 0 && cost > Cap ? times.Select(n => Math.Min(n, Math.Max(2, (int)(n * Cap / cost)))).ToList() : times;
        }

        /// <summary>The plan each of the four picks.</summary>
        public static List<int> Picks(SearchAgent.StudiedDecision x, int from)
        {
            int Best(Func<SearchAgent.StudiedPlayout, double> worth)
            {
                var means = x.Playouts.Select(plan => plan.Skip(from).Average(worth)).ToList();
                return means.IndexOf(means.Max());
            }
            double Won(SearchAgent.StudiedPlayout p) => p.Won is { } won ? won ? 1 : 0 : 0.5;
            double At(SearchAgent.StudiedPlayout p, int turn, Func<GameState, double> judge) => p.At[turn] is { } s ? judge(s) : Won(p);
            double Hand(GameState s) => BoardEvaluator.Default.WinProbability(s, x.Player);
            return
            [
                Best(p => At(p, 1, Hand)),
                Best(p => At(p, 2, s => (Hand(s) + (StudyJudge?.WinProbability(s, x.Player) ?? Hand(s))) / 2)),
                Best(p => (At(p, 1, s => StudyValue?.Value(s, x.Player) ?? Hand(s)) + At(p, 2, Hand)) / 2),
                Best(Won),
            ];
        }
    }
    static Strong StudyStrong;

    /// <summary>
    /// A studied decision as a line: its plans, what the search made of them, and for each plan's playouts who won, after how many turns,
    /// what the standard evaluation gave the player at the first decision after this turn, the next and the one after that (null once the
    /// game was over), and the position after the next turn, where a search's rollout ends, as a dump has positions.
    /// </summary>
    /// <param name="game">The game's name in the file, seed-number, and <paramref name="teacher"/> the study's settings: a run goes on only with its own file.</param>
    static string Studied(int seed, string game, string teacher, SearchAgent.StudiedDecision x, IReadOnlyList<(string Plan, int Rollouts, double WinChance)> searched)
    {
        var me = x.Player;
        static double Short(double v) => Math.Round(v, 4);
        return System.Text.Json.JsonSerializer.Serialize(new
        {
            game, player = me.Value, won = 0.5, turns = 0, teacher, decks = new[] { "", "" },
            study = seed, whole = Math.Min(StudyWhole, x.Playouts[0].Count), turn = x.State.Turn, step = x.State.Step.ToString(), own = x.State.ActivePlayer == me, plans = x.Plans, kinds = x.Kinds, says = x.Says?.Select(Short),
            // Each plan's strong playouts, by deal: 1 won, 0 lost, null neither.
            strong = x.Strong?.Select(plan => plan.Select(p => p.Won is { } won ? won ? 1 : 0 : (int?)null)), strongTurns = x.Strong?.Select(plan => plan.Select(p => p.Turns)),
            // (And what the evaluation and the second judge make of them at each turn's end: less luck in that than in who won.)
            strongAt = x.Strong?.Select(plan => plan.Select(p => p.At.Select(s => s is null ? (double?)null : Short(BoardEvaluator.Default.WinProbability(s, me))))),
            strongLeaf = StudyJudge is not { } second ? null : x.Strong?.Select(plan => plan.Select(p => p.At.Select(s => s is null ? (double?)null : Short(second.WinProbability(s, me))))),
            strongValue = StudyValue is not { } worth ? null : x.Strong?.Select(plan => plan.Select(p => p.At.Select(s => s is null ? (double?)null : Short(worth.Value(s, me))))),
            picks = StudyStrong is null ? null : Strong.Picks(x, StudyStrong.More),
            weight = x.Strong is null ? 0 : Strong.Picks(x, StudyStrong.More).Distinct().Count() > 1 ? 1 : 1 / StudyStrong.Agree,
            seconds = new[] { x.Playouts.Sum(plan => plan.Sum(p => p.Seconds)), x.Strong?.Sum(plan => plan.Sum(p => p.Seconds)) ?? 0 }.Select(s => Math.Round(s, 1)), machine = Environment.MachineName,
            searched = searched.Select(s => new object[] { s.Plan, s.Rollouts, Short(s.WinChance) }),
            playouts = x.Playouts.Select(plan => plan.Select((p, deal) => new
            {
                won = p.Won is { } won ? won ? 1 : 0 : (int?)null, turns = p.Turns, at = p.At.Select(s => s is null ? (double?)null : Short(BoardEvaluator.Default.WinProbability(s, me))),
                later = StudyDepth <= 3 || deal >= StudyWhole ? null : p.At.Skip(2).Take(2).Select(s => s is null ? null : new { features = BoardEvaluator.Default.Features(s, me).Select(Short), rich = PositionFeatures.Of(s, me).Select(Short), cards = PositionCards.Of(s, me).Select(PositionCards.Row) }),
                value = StudyValue is not { } valuing ? null : p.At.Select(s => s is null ? (double?)null : Short(valuing.Value(s, me))),
                also = StudyAlso is not { } other ? null : p.At.Select(s => s is null ? (double?)null : Short(other.Value(s, me))),
                leaf = StudyJudge is not { } judge ? null : p.At.Select(s => s is null ? (double?)null : Short(judge.WinProbability(s, me))),
                features = deal < StudyWhole && p.At[1] is { } f ? BoardEvaluator.Default.Features(f, me).Select(Short) : null, rich = deal < StudyWhole && p.At[1] is { } r ? PositionFeatures.Of(r, me).Select(Short) : null,
                cards = deal < StudyWhole && p.At[1] is { } c ? PositionCards.Of(c, me).Select(Row) : null,
            })),
        }, Json);
    }

    /// <summary>A noted position: with the search's value, whose decision it was (the value is that player's).</summary>
    sealed record Noted(GameState State, int Turn, PlayerId? Decider, double? Value);

    static object[] Row(PositionCards.Entry x) => PositionCards.Row(x);

    public static void Check(string rulesPath, IEnumerable<string> settings)
    {
        settings = settings.ToList();
        var options = settings.Select(x => x.Split('=', 2)).Where(x => x.Length == 2).ToDictionary(x => x[0], x => x[1]);
        int Number(string key, int fallback) => int.TryParse(options.GetValueOrDefault(key), out var value) ? value : fallback;
        var games = Number("games", 1000);
        var seed = Number("seed", 1);
        var agent = options.GetValueOrDefault("agent", "heuristic");
        var coherent = Number("coherent", 1) != 0;
        var serviceDecks = new Lazy<DeckModel>(() => new DeckModel(NetDecks.Load(rulesPath, "decks").Where(x => x.Format == options.GetValueOrDefault("decks") && x.Playable).Select(x => x.Deck).ToList()));
        IDecisionMaker Make(int agentSeed) =>
            agent switch
            {
                "random" => new RandomAgent(agentSeed),
                "heuristic" => new HeuristicAgent(agentSeed),
                // The search bot with the duel service's settings, but for the switches named by without=twins,level: the same games again as an older bot played them.
                "service" => SelfPlayCommands.Service(agentSeed, serviceDecks.Value, Number("threads", Environment.ProcessorCount), options.GetValueOrDefault("without")?.Split(',').ToHashSet(StringComparer.OrdinalIgnoreCase)),
                "search" => new SearchAgent(new HeuristicAgent(agentSeed), new SearchOptions(Seed: agentSeed, RolloutPolicy: s => new HeuristicAgent(s))),
                _ => throw new ArgumentException($"unknown agent {agent}: random, heuristic, search or service"),
            };

        var format = options.GetValueOrDefault("decks");
        var decks = ArenaCommands.DeckPairs(rulesPath, format, coherent, seed, games);
        var standard = BoardEvaluator.Default;
        // dump=positions.jsonl: every position with the standard features and PositionFeatures, for evaltrain.
        var dump = options.ContainsKey("dump");
        // cards=1 (with dump): the cards in each position too, as the player sees it (PositionCards).
        var cards = dump && Number("cards", 0) != 0;
        // every=1 (with agent=search): every searched decision is a position, labelled with the search's value too.
        var every = Number("every", 0) != 0;
        // replays=32 (with dump): only a few positions a game, each from the side of the player to act, its value the share won of that many games played on from it.
        var replays = Number("replays", 0);
        // study=48 (with agent=service and dump): of a tenth of the searched decisions (studyshare=10, in hundredths) each plan is played to the
        // end that many times (SearchAgent.StudiedDecision); the dump is those decisions, a line each.
        StudyDepth = Math.Max(2, Number("depth", 3));
        StudyWhole = Number("whole", int.MaxValue);
        var teacher = $"study={Number("study", 0)},share={Number("studyshare", 10)},depth={StudyDepth},whole={options.GetValueOrDefault("whole", "all")},agent={agent},leaf={Path.GetFileName(options.GetValueOrDefault("leaf", ""))},value={Path.GetFileName(options.GetValueOrDefault("value", ""))}";
        if (Number("strong", 0) is > 0 and var times)
        {
            var (more, rolls) = (Number("strongmore", 24), Number("strongrolls", 8));
            var agree = options.TryGetValue("strongagree", out var some) ? double.Parse(some, System.Globalization.CultureInfo.InvariantCulture) : 1;
            if (Number("study", 0) <= more)
                throw new ArgumentException($"study={Number("study", 0)}: the plans are picked by the deals past the first strongmore={more}.");
            teacher += $",strong={times},more={more},rolls={rolls}{(Number("strongcap", 0) is > 0 and var cap ? $",cap={cap}" : "")}{(agree < 1 ? $",agree={agree.ToString(System.Globalization.CultureInfo.InvariantCulture)}" : "")}";
            StudyStrong = new(s => SelfPlayCommands.Service(s, serviceDecks.Value, 1, rollouts: rolls), times, more, agree, Number("strongcap", 0));
        }
        PolicyModel Values(string path) => PolicyModel.Load(File.Exists(path) || !Path.IsPathRooted(path) ? path : Path.Combine("evals", Path.GetFileName(path)));
        if (options.GetValueOrDefault("value") is { } valued)
            StudyValue = Values(valued);
        if (options.GetValueOrDefault("also") is { } also)
        {
            StudyAlso = Values(also);
            teacher += $",also={Path.GetFileName(also)}";
        }
        if (options.GetValueOrDefault("asked") is { } asked)
        {
            StudyAsked = Values(asked);
            StudyHeard = options.TryGetValue("heard", out var heard) ? Values(heard) : StudyAsked.Hears ? throw new ArgumentException($"{asked} hears a judge: heard=MODEL") : null;
            teacher += $",asked={Path.GetFileName(asked)}";
        }
        if (options.GetValueOrDefault("leaf") is { } leaf)
            StudyJudge = BoardEvaluator.Default.WithJson(File.ReadAllText(File.Exists(leaf) || !Path.IsPathRooted(leaf) ? leaf : Path.Combine("evals", Path.GetFileName(leaf))));
        var (study, studyShare) = (Number("study", 0), Number("studyshare", 10) / 100.0);

        FitGame PlayOne(int g)
        {
            var gameSeed = seed + g;
            var noted = new List<Noted>();
            var studies = new List<string>();
            var game = Game.Start(decks[g], [new Sampler(Make(gameSeed), noted, every, replays, gameSeed, study, studyShare, studies, $"{seed}-{g}", teacher), new Sampler(Make(gameSeed + 7919), noted, every, replays, gameSeed + (study > 0 ? 500_000 : 0), study, studyShare, studies, $"{seed}-{g}", teacher)], gameSeed, mulligans: Number("mulligans", 1) != 0);
            try
            {
                game.Run(maxTurns: 40);
            }
            catch (Exception)
            {
                return new FitGame(g, true, false, []);
            }
            if (game.State.Winner is not { } winner)
                return new FitGame(g, false, false, []);
            if (study > 0)
                return new FitGame(g, false, true, [], studies.Count == 0 ? null : GameRecordFile.Pack(string.Concat(studies.Select(x => x + "\n")), packed: true));
            var positions = new List<Position>();
            foreach (var (state, turn, decider, value) in noted)
                foreach (var player in state.Players.Where(x => replays == 0 || x.Id == decider))
                    positions.Add(new Position(g, turn, player.Id.Value, player.Id == winner, standard.Features(state, player.Id),
                        Matchup.Role(state, player.Id), BoardEvaluator.Outcome(state, player.Id), dump ? PositionFeatures.Of(state, player.Id) : null,
                        value is { } v ? (player.Id == decider ? v : 1 - v) : null, cards ? PositionCards.Of(state, player.Id) : null));
            return new FitGame(g, false, true, positions);
        }

        // play=0-7,12: a box's share of a fit spread over the pool (ArenaWorkers): those games' positions, a line each.
        if (options.TryGetValue("play", out var only))
        {
            Parallel.ForEach(ArenaWorkers.ParseGames(only).Where(g => g >= 0 && g < games).ToList(), new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Number("parallel", 4)) },
                g => Console.WriteLine("FIT " + System.Text.Json.JsonSerializer.Serialize(PlayOne(g), Json)));
            return;
        }

        var clock = Stopwatch.StartNew();
        var spread = options.GetValueOrDefault("workers", "0") is not ("0" or "");
        // Games at once here: in the pool, half the cores, as for an arena; alone, as many as the machine takes.
        var here = Number("parallel", spread ? Math.Max(1, Environment.ProcessorCount / 2) : -1);
        RunLog.Start("evalcheck", new { why = options.GetValueOrDefault("why"), games, seed, agent, decks = format ?? (coherent ? "coherent corpus decks" : "any-color corpus decks"), parallel = here, workers = options.GetValueOrDefault("workers", "0"), @out = options.GetValueOrDefault("out"), settings = options });
        var collected = new ConcurrentDictionary<int, FitGame>();
        var decided = 0;
        var finished = 0;
        // A study's games are written as they come back, and a run given its own file goes on with it.
        using var studied = study > 0 && options.GetValueOrDefault("dump") is { } studyPath ? new GameRecordFile(studyPath, seed) : null;
        if (studied?.Before.Values.FirstOrDefault(x => x.Teacher != teacher) is { } other)
            throw new ArgumentException($"{options["dump"]} is another study's ({other.Teacher}, not {teacher}): give this one a file of its own.");
        if (studied?.Before.Count > 0)
            Console.Error.WriteLine($"Going on with {options["dump"]}: {studied.Before.Count} games there.");
        // The first result for a game counts (in the pool, a slow game may be played twice).
        bool Record(FitGame result, string machine)
        {
            if (!collected.TryAdd(result.Game, result))
                return false;
            if (result.Decided)
                Interlocked.Increment(ref decided);
            if (result.Studies is not null)
                studied?.Add(result.Studies);
            // Progress on stderr: search games take hours.
            if (Interlocked.Increment(ref finished) is var done && done % (study > 0 ? 5 : 50) == 0)
                Console.Error.WriteLine($"[{clock.Elapsed.TotalMinutes:F1} min] {done} of {games} games");
            RunLog.Current?.Event("progress", new { done, games, decided, game = result.Game, machine });
            return true;
        }

        if (!spread)
            Parallel.For(0, games, new ParallelOptions { MaxDegreeOfParallelism = here }, g =>
            {
                if (studied?.Before.ContainsKey(g) != true)
                    Record(PlayOne(g), Environment.MachineName);
            });
        else
        {
            // (A study's games take from one minute to twenty: in batches of only as many as are played at once, most cores wait for the slowest. rounds=6: six times as many.)
            // workers=1: this machine and every bot worker play batches from one queue (parallel=0 leaves this one out).
            var queue = new ArenaWorkers.GameQueue(games);
            foreach (var g in studied?.Before.Keys ?? [])
                queue.Skip(g);
            var passed = settings.Where(x => x.Split('=', 2)[0] is not ("workers" or "parallel" or "out" or "rolesout" or "play" or "verbose" or "why")).ToList();
            ArenaWorkers.Run(options["workers"], rulesPath, new ArenaWorkers.Work("evalcheck", "play", passed, [agent + string.Concat(new[] { ("leaf", "leaf"), ("value", "policy"), ("also", "policy"), ("asked", "policy"), ("heard", "policyjudge") }.Where(x => options.ContainsKey(x.Item1)).Select(x => $",{x.Item2}={options[x.Item1]}"))], (line, machine) =>
            {
                if (!line.StartsWith("FIT ") || System.Text.Json.JsonSerializer.Deserialize<FitGame>(line[4..], Json) is not { } result)
                    return null;
                if (queue.Finish(result.Game))
                    Record(result, machine);
                return result.Game;
            }, Rounds: study > 0 ? Number("rounds", 6) : agent is "search" or "service" ? 2 : 60), Math.Max(0, here), queue, CancellationToken.None).Wait();
            // Every box gave up: the rest are played here.
            Parallel.For(0, games, g =>
            {
                if (!collected.ContainsKey(g) && queue.Finish(g))
                    Record(PlayOne(g), Environment.MachineName);
            });
        }
        var samples = collected.Values.SelectMany(x => x.Positions).OrderBy(x => x.Game).ThenBy(x => x.Turn).ThenBy(x => x.Player).ToList();
        Console.WriteLine($"{games:N0} games of {agent} agents on {format ?? (coherent ? "coherent" : "any-color")} decks, {decided:N0} won by someone, {samples.Count:N0} positions (each from both sides); {clock.Elapsed.TotalSeconds:N0} s");
        if (options.GetValueOrDefault("dump") is { } dumpPath)
        {
            if (study > 0)
            {
                Console.WriteLine($"{studied.Games:N0} games with decisions studied written to {dumpPath}{(studied.Before.Count > 0 ? $" beside the {studied.Before.Count:N0} there" : "")}, {studied.Bytes / 1024.0 / Math.Max(1, studied.Games):N0} KB a game.");
                return;
            }
            using var writer = new StreamWriter(dumpPath);
            writer.WriteLine(System.Text.Json.JsonSerializer.Serialize(new { terms = standard.Terms.Select(x => x.Name), rich = PositionFeatures.Names, agent, games, seed }, Json));
            foreach (var x in samples.Where(x => x.Outcome is null && x.Rich is not null))
                writer.WriteLine(System.Text.Json.JsonSerializer.Serialize(new { x.Game, x.Turn, x.Player, x.Won, x.Features, x.Rich, x.Value, cards = x.Cards?.Select(Row) }, Json));
            Console.WriteLine($"Positions saved to {dumpPath}.");
        }
        // fit=0 (with dump): only the positions, no analysis of the standard terms.
        if (dump && Number("fit", 1) == 0)
            return;
        Console.WriteLine("Predicting whether each player wins, at the first decision of each turn. Log loss of a coin is 0.693.");
        Console.WriteLine($"{"evaluator",-26}{"accuracy",10}{"log loss",10}{"scale",7}   accuracy by turn: 1-4 / 5-8 / 9+");

        // An evaluator's score from a position's features: as BoardEvaluator.Score, a weighted sum over its terms (none of
        // these has role weights), or the outcome once the game is over.
        var index = standard.Terms.Select((term, i) => (term.Name, i)).ToDictionary(x => x.Name, x => x.i);
        double Score(BoardEvaluator evaluator, Position x) => x.Outcome ?? evaluator.Terms.Sum(term =>
            evaluator.Weights[term.Name].Mine * x.Features[2 * index[term.Name]] - evaluator.Weights[term.Name].Theirs * x.Features[2 * index[term.Name] + 1]);
        void Report(string name, Func<Position, double> score, IReadOnlyList<Position> over, bool fixedScale = false)
        {
            var scored = over.Select(x => (Score: score(x), x.Won, x.Turn)).ToList();
            var (logLoss, scale) = fixedScale ? (scored.Average(x => LogLoss(x.Score, x.Won)), 1.0) : BestScale(scored.Select(x => (x.Score, x.Won)).ToList());
            string Accuracy(Func<int, bool> turns)
            {
                var some = scored.Where(x => turns(x.Turn)).ToList();
                return some.Count == 0 ? "-" : $"{some.Average(x => x.Score == 0 ? 0.5 : x.Score > 0 == x.Won ? 1 : 0):P1}";
            }
            Console.WriteLine($"{name,-26}{Accuracy(_ => true),10}{logLoss,10:F3}{scale,7:F1}   {Accuracy(t => t <= 4)} / {Accuracy(t => t is > 4 and <= 8)} / {Accuracy(t => t > 8)}");
        }

        Report("standard", x => Score(standard, x), samples);
        Report("life only", x => Score(standard.Only(t => t.Name == "Life"), x), samples);
        Report("cards in hand only", x => Score(standard.Only(t => t.Name == "Hand"), x), samples);
        foreach (var term in standard.Terms)
        {
            var without = standard.Only(t => t != term);
            Report($"without {term.Name}", x => Score(without, x), samples);
        }

        // Weights fitted on the even games, tested with the standard ones on the odd games.
        var train = samples.Where(x => x.Game % 2 == 0).ToList();
        var test = samples.Where(x => x.Game % 2 == 1).ToList();
        var fitted = Fit(train.Select(x => (x.Features, x.Won)).ToList(), standard.Terms.Count);
        var fittedEvaluator = Evaluator(standard, fitted.Weights);
        Console.WriteLine($"Held out (odd games, {test.Count:N0} positions):");
        Report("standard", x => Score(standard, x), test);
        Report("fitted on even games", x => Score(fittedEvaluator, x), test, fixedScale: true);

        // The same fit with each feature also times the player's role in the matchup (Matchup.Role: +1 beatdown, -1 control).
        double[] WithRole(Position x) => [.. x.Features, .. x.Features.Select(f => f * x.Role)];
        var roles = Fit(train.Select(x => (WithRole(x), x.Won)).ToList(), standard.Terms.Count * 2);
        Report("fitted with roles", x => Dot(roles.Weights, WithRole(x)) + roles.Bias, test, fixedScale: true);
        var roleSpread = samples.Select(x => x.Role).ToList();
        Console.WriteLine($"  roles: {roleSpread.Count(x => x >= 0.99) / (double)roleSpread.Count:P0} whole beatdown, {roleSpread.Count(x => x <= -0.99) / (double)roleSpread.Count:P0} whole control, {roleSpread.Count(x => Math.Abs(x) < 0.01) / (double)roleSpread.Count:P0} mirror");
        var allRoles = Fit(samples.Select(x => (WithRole(x), x.Won)).ToList(), standard.Terms.Count * 2);
        Console.WriteLine($"  {"term",-16}{"mine",8}{"theirs",8}   {"beatdown mine",14}{"theirs",8}   (role weights, logistic units: added for the beatdown, taken away for the control)");
        for (var i = 0; i < standard.Terms.Count; i++)
            Console.WriteLine($"  {standard.Terms[i].Name,-16}{allRoles.Weights[2 * i],8:F3}{-allRoles.Weights[2 * i + 1],8:F3}   {allRoles.Weights[2 * standard.Terms.Count + 2 * i],14:F3}{-allRoles.Weights[2 * standard.Terms.Count + 2 * i + 1],8:F3}");

        // The fit on all the games, in logistic units (scale 1), and on the standard's scale where creatures (mine) weigh as they do there.
        var all = Fit(samples.Select(x => (x.Features, x.Won)).ToList(), standard.Terms.Count);
        var final = Evaluator(standard, all.Weights);
        var unit = final.Weights["Creatures"].Mine / standard.Weights["Creatures"].Mine;
        Console.WriteLine($"Fitted on all games (bias {all.Bias:F3}, near 0 as positions are taken from both sides); logistic units, then rescaled so creatures (mine) weigh {standard.Weights["Creatures"].Mine:F2}:");
        Console.WriteLine($"  {"term",-16}{"mine",8}{"theirs",8}   {"mine",8}{"theirs",8}   standard");
        foreach (var term in standard.Terms)
        {
            var (mine, theirs) = final.Weights[term.Name];
            Console.WriteLine($"  {term.Name,-16}{mine,8:F3}{theirs,8:F3}   {mine / unit,8:F2}{theirs / unit,8:F2}   {standard.Weights[term.Name].Mine:F2}");
        }
        Console.WriteLine($"  The standard weights at their best scale correspond to a scale of {1 / unit:F2} for the rescaled ones.");
        if (options.GetValueOrDefault("out") is { } path)
        {
            File.WriteAllText(path, final.ToJson());
            Console.WriteLine($"Saved to {path}.");
        }
        // With roles: the role fit, base and role weights, in logistic units.
        if (options.GetValueOrDefault("rolesout") is { } rolesPath)
        {
            var count = standard.Terms.Count;
            var withRoles = standard.With(
                standard.Terms.Select((term, i) => (term.Name, Weights: (allRoles.Weights[2 * i], -allRoles.Weights[2 * i + 1]))).ToDictionary(x => x.Name, x => x.Weights), scale: 1,
                roleWeights: standard.Terms.Select((term, i) => (term.Name, Weights: (allRoles.Weights[2 * count + 2 * i], -allRoles.Weights[2 * count + 2 * i + 1]))).ToDictionary(x => x.Name, x => x.Weights));
            File.WriteAllText(rolesPath, withRoles.ToJson());
            Console.WriteLine($"Role fit saved to {rolesPath}.");
        }
        RunLog.Current?.Event("end", new { minutes = Math.Round(clock.Elapsed.TotalMinutes, 1), decided, positions = samples.Count });
    }

    /// <summary>The standard terms with fitted weights (features in pairs: the player's, the opponents'), in logistic units.</summary>
    static BoardEvaluator Evaluator(BoardEvaluator basis, double[] weights) =>
        basis.With(basis.Terms.Select((term, i) => (term.Name, Weights: (weights[2 * i], -weights[2 * i + 1]))).ToDictionary(x => x.Name, x => x.Weights), scale: 1);

    static double Dot(double[] weights, double[] features) => weights.Zip(features, (w, f) => w * f).Sum();

    /// <summary>The scale dividing scores into logistic units that fits best, and its mean log loss.</summary>
    static (double LogLoss, double Scale) BestScale(IReadOnlyList<(double Score, bool Won)> scored)
    {
        var best = (LogLoss: double.MaxValue, Scale: 0.0);
        for (var scale = 0.25; scale <= 40; scale *= 1.1)
        {
            var loss = scored.Average(x => LogLoss(x.Score / scale, x.Won));
            if (loss < best.LogLoss)
                best = (loss, scale);
        }
        return best;
    }

    static double LogLoss(double logit, bool won)
    {
        var p = Math.Clamp(BoardEvaluator.Logistic(logit), 1e-9, 1 - 1e-9);
        return won ? -Math.Log(p) : -Math.Log(1 - p);
    }

    /// <summary>Logistic regression by gradient descent on standardized features, with a little L2; weights returned for the raw features.</summary>
    static (double[] Weights, double Bias) Fit(IReadOnlyList<(double[] Features, bool Won)> data, int terms)
    {
        var n = terms * 2;
        var mean = new double[n];
        var sd = new double[n];
        for (var j = 0; j < n; j++)
        {
            mean[j] = data.Average(x => x.Features[j]);
            sd[j] = Math.Sqrt(data.Average(x => Math.Pow(x.Features[j] - mean[j], 2)));
            if (sd[j] < 1e-9)
                sd[j] = 1;
        }
        var z = data.Select(x => (Features: x.Features.Select((f, j) => (f - mean[j]) / sd[j]).ToArray(), x.Won)).ToList();
        var w = new double[n];
        var bias = 0.0;
        const double Rate = 0.1, L2 = 1e-3;
        for (var step = 0; step < 3000; step++)
        {
            var gradient = new double[n];
            var gradientBias = 0.0;
            foreach (var (features, won) in z)
            {
                var error = BoardEvaluator.Logistic(Dot(w, features) + bias) - (won ? 1 : 0);
                for (var j = 0; j < n; j++)
                    gradient[j] += error * features[j];
                gradientBias += error;
            }
            for (var j = 0; j < n; j++)
                w[j] -= Rate * (gradient[j] / z.Count + L2 * w[j]);
            bias -= Rate * gradientBias / z.Count;
        }
        // Back to raw features: w·(f − mean)/sd + b = (w/sd)·f + (b − Σ w·mean/sd).
        var raw = w.Select((x, j) => x / sd[j]).ToArray();
        return (raw, bias - raw.Select((x, j) => x * mean[j]).Sum());
    }
}
