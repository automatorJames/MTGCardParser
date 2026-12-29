using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;
using MTGEngine.Core;

namespace ConsoleUtility;

/// <summary>A choice where two bots part: what the one that plays took and what the other would have, and what either comes to.</summary>
/// <param name="Took">How the bot that plays saw its play and the other's (win chances, the policy's word in them if it has one); null for one it didn't weigh.</param>
/// <param name="Other">The same as the other bot saw them.</param>
/// <param name="Won">Of <paramref name="Playouts"/> to the end by simple players, on the same fresh deals, how many the taken play won, then the other.</param>
/// <param name="Strong">Of <paramref name="StrongPlayouts"/> by the strong bots, how many each won, one not decided by turn 40 counting half.</param>
/// <param name="By">Which other bot, where several are asked.</param>
/// <param name="StrongBy">By each strong bot alone, where there are several: the taken play's wins, then the other's.</param>
sealed record PartedChoice(int Decision, int Turn, string Step, bool OwnTurn, string Taken, string Otherwise, string KindTaken, string KindOtherwise, double?[] Took, double?[] Other,
    double[] Won, int Playouts, double[] Strong, int StrongPlayouts, string By = null, double[][] StrongBy = null);

/// <summary>A choice of how to attack that was put to all the bots: how many creatures could attack, how many of the opponent's stood untapped, and how many each bot sent (null: it chose something else than an attack or none).</summary>
/// <param name="Sent">The bot that plays first, then the others in their order.</param>
/// <param name="Plans">How many plans there were to choose from.</param>
sealed record AskedAttack(int Decision, int Turn, int Able, int Against, int Plans, int?[] Sent);

/// <summary>An attack declared by the bot that plays, those with a single plan to choose from included: how many could, how many untapped creatures stood against them, how many went.</summary>
sealed record MadeAttack(int Turn, int Able, int Against, int Sent);

/// <summary>
/// A search bot that plays as it would alone, while another is asked what it would do at each of its choices, with the same deals and luck. Where they part, both plays
/// are played to the end on the same fresh deals of what is hidden, by simple players and by a strong one: which of two bots is right where they differ, a much
/// smaller question than which wins more games. Several others may be asked, and only at one step of the player's own turns.
/// </summary>
/// <param name="others">The other bots, by name.</param>
/// <param name="strongPlayers">Who plays strongly; each plays <paramref name="strong"/> of the playouts.</param>
/// <param name="at">Only at this step of the player's own turns (null: everywhere).</param>
/// <param name="from">Only from this one of the player's own turns on.</param>
/// <param name="to">And to this one.</param>
/// <param name="where">Only at positions of this kind (null: all), as the player to choose sees them.</param>
sealed class PartedChoices(SearchAgent plays, IReadOnlyList<(string Name, Func<SearchAgent> Make)> others, int playouts, int strong, IReadOnlyList<Func<int, IDecisionMaker>> strongPlayers, Step? at = null, int from = 0, int to = int.MaxValue, Func<GameState, PlayerId, bool> where = null) : IGameDecisionMaker
{
    public List<PartedChoice> Found { get; } = [];
    public List<AskedAttack> Asked { get; } = [];
    public List<MadeAttack> Made { get; } = [];

    public DecisionResponse Decide(GameState state, Decision decision) => plays.Decide(state, decision);

    bool Here(GameState state, PlayerId player) => (state.Turn + 1) / 2 is var own && own >= from && own <= to && (at is not { } step || state.Step == step && state.ActivePlayer == player);

    /// <summary>Whether the player is about to attack and has a creature that two blockers together would kill for less, as the rollouts' player of <c>ganged=1</c> sees it.</summary>
    public static bool Offered(GameState state, PlayerId player) => state.ActivePlayer == player && state.Step == Step.BeginCombat && state.StackIsEmpty
        && CombatPlans.Attacks(state, player).SelectMany(x => x).Distinct().Any(x => CombatPlans.OfferedToTwo(state, player, x));

    /// <summary>Whether either player has an equipment on the battlefield.</summary>
    public static bool Equipment(GameState state, PlayerId player) => state.Battlefield.Any(x => !x.FaceDown && x.Card.Subtypes.Contains("Equipment"));

    /// <summary>Whether the player holds a counterspell with another mode, or an instant that draws.</summary>
    public static bool Modal(GameState state, PlayerId player) => Holds(state, player, CardRoles.CountersOrElse);
    public static bool Flow(GameState state, PlayerId player) => Holds(state, player, x => x.IsInstant && CardRoles.Of(x) == Role.CardFlow);
    static bool Holds(GameState state, PlayerId player, Func<CardDefinition, bool> kind) => state.Player(player).Hand.Any(x => state.Object(x) is { } card && kind(card.Card));

    static int Against(GameState state, PlayerId player) => state.Battlefield.Count(x => x.Controller != player && !x.Tapped && Characteristics.Of(state, x).IsCreature);

    public DecisionResponse Decide(Game game, Decision decision)
    {
        var (before, searched) = (plays.Stats.Decisions, plays.Stats.Searched);
        var response = plays.Decide(game, decision);
        var state = game.State;
        if (decision is ChooseAttackers { Candidates.Count: > 0 } attackers && (state.Turn + 1) / 2 is var own && own >= from && own <= to)
            Made.Add(new(state.Turn, attackers.Candidates.Count, Against(state, attackers.Player), response.Attacks is { Count: > 0 } sentAt ? sentAt.Select(x => x.Attacker).Distinct().Count() : response.Objects?.Count ?? 0));
        if (decision is not ChooseAction { Paying: null } choose || !Here(state, choose.Player) || where?.Invoke(state, choose.Player) == false || plays.Stats.Searched == searched || plays.LastTaken is not { } taken || !game.CanCopy)
            return response;
        // (What each play comes to is played out once, whichever bots would make it.)
        var known = new Dictionary<string, (double[] Won, double[][] Strong)>();
        var (sent, options, able) = (new List<int?>(), 0, 0);
        foreach (var (name, make) in others)
        {
            var twin = make();
            twin.Stats.Decisions = before;
            twin.Decide(game, decision);
            if (twin.Stats.Searched == 0 || twin.LastTaken is not { } otherwise)
            {
                sent.Add(null);
                continue;
            }
            var plans = twin.Plans(game, choose).GroupBy(x => x.Describe(state, choose.Options)).ToDictionary(x => x.Key, x => x.First());
            if (sent.Count == 0)
                (options, able) = (plans.Count, plans.Values.SelectMany(x => x.Attackers ?? []).Distinct().Count());
            int? Sends(string plan) => plans.GetValueOrDefault(plan)?.Attackers?.Count;
            if (sent.Count == 0)
                sent.Add(Sends(taken));
            sent.Add(Sends(otherwise));
            if (otherwise == taken || !plans.TryGetValue(taken, out var one) || !plans.TryGetValue(otherwise, out var two))
                continue;
            double[] Played(int times, Func<int, IDecisionMaker> by) => times == 0 ? null
                : [.. twin.Study(game, choose.Player, choose.Options, [one, two], times, before, players: by).Select(x => x.Sum(y => y.Won is { } won ? won ? 1 : 0 : 0.5))];
            double?[] Seen(SearchAgent by) => [.. new[] { taken, otherwise }.Select(x => by.LastSearch.Where(y => y.Plan == x).Select(y => (double?)Math.Round(y.WinChance, 3)).FirstOrDefault())];
            var (won, strongly) = known.TryGetValue(otherwise, out var had) ? had : known[otherwise] = (Played(playouts, null), strong == 0 ? null : [.. strongPlayers.Select(by => Played(strong, by))]);
            Found.Add(new(before, state.Turn, state.Step.ToString(), state.ActivePlayer == choose.Player, taken, otherwise,
                SearchAgent.Kind(state, choose.Player, choose.Options, one), SearchAgent.Kind(state, choose.Player, choose.Options, two), Seen(plays), Seen(twin),
                won, playouts, strongly is null ? null : [strongly.Sum(x => x[0]), strongly.Sum(x => x[1])], strong * strongPlayers.Count, others.Count > 1 ? name : null, strongPlayers.Count > 1 ? strongly : null));
        }
        if (at == Step.BeginCombat && sent.Count == others.Count + 1)
            Asked.Add(new(before, state.Turn, able, Against(state, choose.Player), options, [.. sent]));
        return response;
    }

    /// <summary>How often they parted, and how far the plays taken were ahead of the others, with 95% intervals over the deck pairs (the choices of a pair aren't apart from each other).</summary>
    public static void Tell(IReadOnlyList<(int Pair, PartedChoice Choice)> all, int searched, Action<string> say)
    {
        say($"  Parted at {all.Count} of A's {searched:N0} searched decisions.");
        void Ahead(string name, IEnumerable<(int Pair, PartedChoice Choice)> of)
        {
            var some = of.ToList();
            string Mean(Func<PartedChoice, double?> gain)
            {
                var known = some.Where(x => gain(x.Choice) is not null).GroupBy(x => x.Pair).Select(x => (Sum: x.Sum(y => gain(y.Choice).Value), Count: x.Count())).ToList();
                if (known.Count < 2)
                    return "-";
                var (n, mean) = (known.Sum(x => x.Count), known.Sum(x => x.Sum) / known.Sum(x => x.Count));
                var error = Math.Sqrt(known.Sum(x => Math.Pow(x.Sum - mean * x.Count, 2)) * known.Count / (known.Count - 1.0)) / n;
                return $"{100 * mean:+0.0;-0.0} ±{196 * error:0.0}";
            }
            say($"    {name} ({some.Count}): the play taken ahead by {Mean(x => (x.Won[0] - x.Won[1]) / x.Playouts)} points by simple play{(some.Any(x => x.Choice.Strong is not null) ? $", {Mean(x => x.Strong is null ? null : (x.Strong[0] - x.Strong[1]) / x.StrongPlayouts)} by strong play" : "")}");
        }
        if (all.Count == 0)
            return;
        foreach (var by in all.Where(x => x.Choice.By is not null).GroupBy(x => x.Choice.By))
            Ahead($"against {by.Key}", by);
        if (all.Any(x => x.Choice.By is not null))
            return;
        Ahead("all", all);
        foreach (var kind in all.GroupBy(x => $"{x.Choice.KindTaken} for {x.Choice.KindOtherwise}").OrderByDescending(x => x.Count()).Take(8))
            Ahead(kind.Key, kind);
    }
}
