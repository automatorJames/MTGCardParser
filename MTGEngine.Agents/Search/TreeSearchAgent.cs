using System.Diagnostics;
using MTGEngine.Agents.Evaluation;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Core;

namespace MTGEngine.Agents.Search;

/// <summary>How a <see cref="TreeSearchAgent"/> spends its effort.</summary>
/// <param name="Iterations">Iterations for one decision: each is one copy of the game played to the horizon.</param>
/// <param name="Horizon">Iterations play through the end of the turn this many after the current one.</param>
/// <param name="Exploration">The UCB constant: how much an untried-looking move is favoured over a good-looking one.</param>
/// <param name="TargetOptions">The likeliest targets (by <see cref="HeuristicAgent.Rank"/>) a target prompt offers as moves.</param>
/// <param name="MaxCandidates">Actions at one choice at most, as for <see cref="SearchAgent"/>.</param>
/// <param name="Parallelism">Iterations run at once at most (default: the processor count; never more than an eighth of the iterations, and with 1 the search repeats exactly from its seed).</param>
/// <param name="Seed">Seeds the redeals and the rollout agents.</param>
/// <param name="Evaluator">Scores where an iteration ends (default: <see cref="BoardEvaluator.Default"/>).</param>
/// <param name="OpponentLevels">Whether the opponents' decisions are levels of the tree too (searched for their best), or left to the rollout policy (a model of how they play).</param>
/// <param name="RolloutPolicy">Plays both sides once an iteration leaves the tree, and every decision that isn't a tree move.</param>
public sealed record TreeSearchOptions(
    int Iterations = 48,
    int Horizon = 1,
    double Exploration = 0.5,
    int TargetOptions = 3,
    int MaxCandidates = 10,
    int? Parallelism = null,
    int Seed = 1,
    BoardEvaluator Evaluator = null,
    bool OpponentLevels = true,
    Func<int, IDecisionMaker> RolloutPolicy = null);

/// <summary>
/// Chooses by information-set Monte Carlo tree search (Cowling, Powley and Whitehouse 2012): at each
/// <see cref="ChooseAction"/> that can be copied, a tree of decisions is grown over many iterations, each a copy of the
/// game with the hidden cards dealt again (<see cref="HiddenInformation.Redeal"/>) and played to the horizon.
/// <para>
/// Every decision of either player that offers a few distinct moves is a level of the tree: action choices (the distinct
/// actions, without mana abilities, and without passing when a land can be played), target prompts (the likeliest
/// targets), attack and block declarations (the plans of <see cref="CombatPlans"/>), yes-or-no questions (kicker, "you
/// may", paying for a counterspell's unless), modes, and numbers (the ends of the range and a few between). An iteration walks down by UCB
/// from the deciding player's side, counting each move as available wherever it was offered (moves differ between
/// redeals), adds one new move, then leaves the rest to the rollout policy and backs the evaluation up the path. Iterations
/// run in parallel on one tree, with a virtual loss on the moves in flight.
/// </para>
/// <para>
/// The root move with the most visits is played; the decisions after it that can't be copied (its targets, the attack or
/// block that follows) take the most visited move under it, passing over the opponent's levels by their most visited move.
/// </para>
/// </summary>
public sealed class TreeSearchAgent(IDecisionMaker fallback, TreeSearchOptions options = null) : IGameDecisionMaker
{
    readonly TreeSearchOptions _options = options ?? new TreeSearchOptions();
    readonly BoardEvaluator _evaluator = options?.Evaluator ?? BoardEvaluator.Default;
    readonly Func<int, IDecisionMaker> _policy = options?.RolloutPolicy ?? (seed => new HeuristicAgent(seed));

    /// <summary>The node under the move just played, for the decisions that follow it before the next search.</summary>
    Node _follow;
    int _decisions;

    public SearchStats Stats { get; } = new();

    /// <summary>The last search's root moves with their visits and mean win chance, most visited first.</summary>
    public IReadOnlyList<(string Move, int Visits, double WinChance)> LastSearch { get; private set; } = [];

    sealed class Node
    {
        public readonly Dictionary<string, Edge> Edges = [];
    }

    sealed class Edge(PlayerId player)
    {
        public readonly PlayerId Player = player;
        public int Visits, Available;
        public double Total;
        public readonly Node Child = new();
    }

    /// <summary>A move at a tree decision: its key (the same across redeals) and the response that makes it.</summary>
    sealed record Move(string Key, DecisionResponse Response);

    public DecisionResponse Decide(GameState state, Decision decision) => fallback.Decide(state, decision);

    public DecisionResponse Decide(Game game, Decision decision) => Companions.RatherThanPass(game.State, decision, Decided(game, decision));

    DecisionResponse Decided(Game game, Decision decision)
    {
        var state = game.State;
        if (decision is not ChooseAction choose || !game.CanCopy)
            return Follow(state, decision) ?? fallback.Decide(state, decision);

        _follow = null;
        Stats.Decisions++;
        if (PaysBeforehand.Due(state, choose) is { } due)
            return DecisionResponse.Choose(due);
        var moves = Moves(state, decision, _options);
        if (moves is null || moves.Count == 0)
            return fallback.Decide(state, decision);
        // One move still gets a search when its own attack or block declaration comes next: the tree's next levels hold the plans.
        if (moves.Count == 1 && !DeclarationNext(state, choose.Player))
            return moves[0].Response;

        var clock = Stopwatch.StartNew();
        var root = new Node();
        var me = choose.Player;
        var through = state.Turn + _options.Horizon;
        var decisionNumber = ++_decisions;
        var failed = 0;
        // Iterations in flight at once can't learn from each other: at most one in eight of the budget runs at a time, so
        // the tree still steers most of them (with every iteration at once it would only be uniform sampling).
        var parallelism = Math.Clamp(Math.Min(_options.Parallelism ?? Environment.ProcessorCount, _options.Iterations / 8), 1, int.MaxValue);
        void One(int i)
        {
            if (!Iterate(game, root, me, through, Seeds.Combine(_options.Seed, decisionNumber, i)))
                Interlocked.Increment(ref failed);
        }
        if (parallelism == 1)
            for (var i = 0; i < _options.Iterations; i++)
                One(i);
        else
            Parallel.For(0, _options.Iterations, new ParallelOptions { MaxDegreeOfParallelism = parallelism }, One);
        Stats.Searched++;
        Stats.Rollouts += _options.Iterations;
        Stats.FailedRollouts += failed;
        Stats.Seconds += clock.Elapsed.TotalSeconds;

        var ranked = root.Edges.OrderByDescending(x => x.Value.Visits).ThenByDescending(x => x.Value.Visits == 0 ? 0 : x.Value.Total / x.Value.Visits).ToList();
        LastSearch = ranked.Select(x => (x.Key, x.Value.Visits, x.Value.Visits == 0 ? 0 : x.Value.Total / x.Value.Visits)).ToList();
        // With one move the root wasn't a level of the tree: its first level is what follows (the declaration).
        if (moves.Count == 1)
        {
            _follow = root;
            return moves[0].Response;
        }
        if (ranked.Count == 0 || moves.FirstOrDefault(x => x.Key == ranked[0].Key) is not { } best)
            return fallback.Decide(state, decision);
        _follow = ranked[0].Value.Child;
        return best.Response;
    }

    static bool DeclarationNext(GameState state, PlayerId me) =>
        state.StackIsEmpty && (state.ActivePlayer == me && state.Step == Step.BeginCombat && CombatPlans.Attacks(state, me).Count > 1
            || state.ActivePlayer != me && state.Step == Step.DeclareAttackers && CombatPlans.Blocks(state, me).Count > 1);

    /// <summary>A decision after the move played and before the next search: the most visited move under it, if the tree has this decision's moves.</summary>
    DecisionResponse Follow(GameState state, Decision decision)
    {
        if (_follow is null || Moves(state, decision, _options) is not { Count: > 0 } moves)
            return null;
        var node = _follow;
        // Pass over the opponents' levels by their most visited move (what they most likely did).
        for (var depth = 0; depth < 8 && node.Edges.Count > 0 && node.Edges.Values.First().Player != decision.Player; depth++)
            node = node.Edges.Values.MaxBy(x => x.Visits).Child;
        // (A KeyValuePair is a struct: MaxBy over none throws rather than giving null.)
        var best = node.Edges.Where(x => x.Value.Player == decision.Player && moves.Any(m => m.Key == x.Key)).OrderByDescending(x => x.Value.Visits).FirstOrDefault();
        if (best.Value is null)
        {
            _follow = null;
            return null;
        }
        _follow = best.Value.Child;
        return moves.First(x => x.Key == best.Key).Response;
    }

    /// <summary>One iteration: a redealt copy played to the horizon by the tree, then the rollout policy; its evaluation backed up the path. False if the copy failed.</summary>
    bool Iterate(Game game, Node root, PlayerId me, int through, int seed)
    {
        var state = HiddenInformation.Redeal(game.State, me, new Random(seed));
        var walker = new Walker(this, root, me);
        var agents = game.State.Players.Select(p => (IDecisionMaker)new Seat(walker, _policy(seed + 7919 * (p.Id.Value + 1)))).ToList();
        var copy = game.Copy(agents, seed: seed, state: state);
        double value;
        try
        {
            copy.Continue(maxTurns: int.MaxValue, throughTurn: through);
            value = _evaluator.WinProbability(copy.State, me);
        }
        catch (Exception)
        {
            walker.Abandon();
            return false;
        }
        walker.BackUp(value);
        return true;
    }

    /// <summary>One seat of an iteration's copy: tree decisions go to the walker while it's in the tree, the rest to this seat's rollout agent.</summary>
    sealed class Seat(Walker walker, IDecisionMaker policy) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => walker.Decide(state, decision, policy) ?? policy.Decide(state, decision);
    }

    /// <summary>An iteration's way down the tree, shared by both seats: decisions come in the order the game asks them.</summary>
    sealed class Walker(TreeSearchAgent search, Node start, PlayerId me)
    {
        readonly Node root = start;
        Node _node = start;
        bool _inTree = true;
        readonly List<Edge> _path = [];

        public DecisionResponse Decide(GameState state, Decision decision, IDecisionMaker policy)
        {
            if (!_inTree || decision.Player != me && !search._options.OpponentLevels || Moves(state, decision, search._options) is not { Count: > 1 } moves)
                return null;
            var player = decision.Player;
            Edge chosen;
            Move move;
            lock (root)
            {
                foreach (var m in moves)
                    if (_node.Edges.TryGetValue(m.Key, out var known))
                        known.Available++;
                // A move not yet tried is tried first: the rollout policy's own choice before the others.
                var preferred = policy.Decide(state, decision);
                var untried = moves.Where(m => !_node.Edges.ContainsKey(m.Key)).OrderBy(m => Same(m.Response, preferred) ? 0 : 1).FirstOrDefault();
                if (untried is not null)
                {
                    move = untried;
                    chosen = _node.Edges[move.Key] = new Edge(player) { Available = 1 };
                    _inTree = false;
                }
                else
                {
                    var c = search._options.Exploration;
                    (move, chosen) = moves.Select(m => (m, _node.Edges[m.Key]))
                        .MaxBy(x => Value(x.Item2, player) + c * Math.Sqrt(Math.Log(Math.Max(1, x.Item2.Available)) / Math.Max(1, x.Item2.Visits)));
                }
                // A virtual loss while the iteration is out: the move looks worse to the next iterations until it's back.
                chosen.Visits++;
                chosen.Total += player == me ? 0 : 1;
                _node = chosen.Child;
            }
            _path.Add(chosen);
            return move.Response;
        }

        double Value(Edge edge, PlayerId player)
        {
            var mean = edge.Visits == 0 ? 0.5 : edge.Total / edge.Visits;
            return player == me ? mean : 1 - mean;
        }

        public void BackUp(double value)
        {
            lock (root)
                foreach (var edge in _path)
                    edge.Total += value - (edge.Player == me ? 0 : 1);
        }

        /// <summary>A failed copy: the virtual losses are taken back and nothing is learned.</summary>
        public void Abandon()
        {
            lock (root)
                foreach (var edge in _path)
                {
                    edge.Visits--;
                    edge.Total -= edge.Player == me ? 0 : 1;
                }
        }
    }

    static bool Same(DecisionResponse a, DecisionResponse b) =>
        a.Index == b.Index && a.Yes == b.Yes && a.Number == b.Number && (a.Targets ?? []).SequenceEqual(b.Targets ?? []) && (a.Objects ?? []).ToHashSet().SetEquals(b.Objects ?? [])
        && (a.Blocks ?? []).ToHashSet().SetEquals(b.Blocks ?? []) && (a.Amounts ?? []).SequenceEqual(b.Amounts ?? []);

    /// <summary>The moves of a tree decision, or null when the decision isn't one (it goes to the rollout policy).</summary>
    static List<Move> Moves(GameState state, Decision decision, TreeSearchOptions options)
    {
        switch (decision)
        {
            case ChooseAction action:
            {
                var landToPlay = action.Options.Any(x => x is PlayLand);
                var seen = new HashSet<string>();
                var moves = new List<(int Index, string Key, int Cost)>();
                for (var i = 0; i < action.Options.Count; i++)
                {
                    var option = action.Options[i];
                    if (option is ActivateAbility ability && SearchAgent.PaidAutomatically(state, ability) || landToPlay && option is PassPriority || option is PayBeforehand or TakeCompanion or IgnoreSearchTax)
                        continue;
                    var key = SearchAgent.Key(state, option);
                    if (seen.Add(key))
                        moves.Add((i, key, SearchAgent.Cost(state, option)));
                }
                if (moves.Count > options.MaxCandidates)
                    moves = moves.OrderBy(x => action.Options[x.Index] switch { PassPriority => 0, PlayLand => 1, _ => 2 }).ThenByDescending(x => x.Cost)
                        .Take(options.MaxCandidates).OrderBy(x => x.Index).ToList();
                return moves.Select(x => new Move(x.Key, DecisionResponse.Choose(x.Index))).ToList();
            }
            case ChooseTargets { Prompt: "Choose a target" } targets when targets.Candidates.Count > 1 && options.TargetOptions > 1:
            {
                var ranked = HeuristicAgent.Rank(state, targets);
                return ranked.Take(options.TargetOptions).Select(first =>
                {
                    var rest = ranked.Where(x => !x.Target.Equals(first.Target)).Where((x, i) => i + 1 < targets.Min || x.Score > 0).Select(x => x.Target);
                    var chosen = new[] { first.Target }.Concat(rest.Take(Math.Max(0, targets.Max - 1))).ToList();
                    return new Move("target " + string.Join(",", chosen.Select(Describe(state))), DecisionResponse.Of(chosen));
                }).ToList();
            }
            case ChooseAttackers attackers:
                return CombatPlans.Attacks(state, attackers.Player)
                    .Select(plan => attackers.Candidates.Where(plan.Contains).ToList())
                    .Select(chosen => new Move("attack " + string.Join(",", chosen.Select(x => state.Object(x)?.Card.Name ?? x.ToString()).Order()), DecisionResponse.Of(chosen)))
                    .DistinctBy(x => x.Key).ToList();
            case ChooseBlockers blockers:
                return CombatPlans.Blocks(state, blockers.Player)
                    .Select(plan => SearchAgent.Legal(plan, blockers))
                    .Select(chosen => new Move("block " + string.Join(",", chosen.Select(x => $"{state.Object(x.Item1)?.Card.Name}>{state.Object(x.Item2)?.Card.Name}").Order()), new DecisionResponse(Blocks: chosen)))
                    .DistinctBy(x => x.Key).ToList();
            case YesNo:
                return [new Move("yes", new DecisionResponse(Yes: true)), new Move("no", new DecisionResponse(Yes: false))];
            case ChooseOne one when one.Options.Count > 1:
                return one.Options.Select((x, i) => new Move($"one {i} {x}", DecisionResponse.Choose(i))).ToList();
            case ChooseNumber number when number.Max > number.Min:
            {
                // The ends and up to three numbers between them.
                var span = number.Max - number.Min;
                return Enumerable.Range(0, Math.Min(span, 4) + 1).Select(i => number.Min + (int)Math.Round(span * i / (double)Math.Min(span, 4))).Concat(number.Suggested is { } even ? [even] : []).Distinct()
                    .Select(x => new Move($"number {x}", new DecisionResponse(Number: x))).ToList();
            }
            default:
                return null;
        }
    }

    static Func<TargetRef, string> Describe(GameState state) =>
        x => x.IsPlayer ? $"player {x.Player}" : x.IsObject ? $"{state.Object(x.Object.Value)?.Card.Name}@{(state.Object(x.Object.Value) is { } o ? o.Controller.ToString() : "")}" : "ability";
}
