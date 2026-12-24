using MTGEngine.Agents.Search;
using MTGEngine.Core;

namespace ConsoleUtility;

/// <summary>A choice where two bots part: what the one that plays took and what the other would have, and what either comes to.</summary>
/// <param name="Took">How the bot that plays saw its play and the other's (win chances, the policy's word in them if it has one); null for one it didn't weigh.</param>
/// <param name="Other">The same as the other bot saw them.</param>
/// <param name="Won">Of <paramref name="Playouts"/> to the end by simple players, on the same fresh deals, how many the taken play won, then the other.</param>
/// <param name="Strong">Of <paramref name="StrongPlayouts"/> by the strong bot, how many each won, one not decided by turn 40 counting half.</param>
sealed record PartedChoice(int Decision, int Turn, string Step, bool OwnTurn, string Taken, string Otherwise, string KindTaken, string KindOtherwise, double?[] Took, double?[] Other,
    double[] Won, int Playouts, double[] Strong, int StrongPlayouts);

/// <summary>
/// A search bot that plays as it would alone, while another is asked what it would do at each of its choices, with the same deals and luck. Where they part, both plays
/// are played to the end on the same fresh deals of what is hidden, by simple players and by a strong one: which of two bots is right where they differ, a much
/// smaller question than which wins more games.
/// </summary>
sealed class PartedChoices(SearchAgent plays, Func<SearchAgent> other, int playouts, int strong, Func<int, IDecisionMaker> strongPlayer) : IGameDecisionMaker
{
    public List<PartedChoice> Found { get; } = [];

    public DecisionResponse Decide(GameState state, Decision decision) => plays.Decide(state, decision);

    public DecisionResponse Decide(Game game, Decision decision)
    {
        var (before, searched) = (plays.Stats.Decisions, plays.Stats.Searched);
        var response = plays.Decide(game, decision);
        if (decision is not ChooseAction { Paying: null } choose || plays.Stats.Searched == searched || plays.LastTaken is not { } taken || !game.CanCopy)
            return response;
        var twin = other();
        twin.Stats.Decisions = before;
        twin.Decide(game, decision);
        if (twin.Stats.Searched == 0 || twin.LastTaken is not { } otherwise || otherwise == taken)
            return response;
        var plans = twin.Plans(game, choose).GroupBy(x => x.Describe(game.State, choose.Options)).ToDictionary(x => x.Key, x => x.First());
        if (!plans.TryGetValue(taken, out var one) || !plans.TryGetValue(otherwise, out var two))
            return response;
        double[] Played(int times, Func<int, IDecisionMaker> by) => times == 0 ? null
            : [.. twin.Study(game, choose.Player, choose.Options, [one, two], times, before, players: by).Select(x => x.Sum(y => y.Won is { } won ? won ? 1 : 0 : 0.5))];
        double?[] Seen(SearchAgent by) => [.. new[] { taken, otherwise }.Select(x => by.LastSearch.Where(y => y.Plan == x).Select(y => (double?)Math.Round(y.WinChance, 3)).FirstOrDefault())];
        Found.Add(new(before, game.State.Turn, game.State.Step.ToString(), game.State.ActivePlayer == choose.Player, taken, otherwise,
            SearchAgent.Kind(game.State, choose.Player, choose.Options, one), SearchAgent.Kind(game.State, choose.Player, choose.Options, two), Seen(plays), Seen(twin),
            Played(playouts, null), playouts, Played(strong, strongPlayer), strong));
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
        Ahead("all", all);
        foreach (var kind in all.GroupBy(x => $"{x.Choice.KindTaken} for {x.Choice.KindOtherwise}").OrderByDescending(x => x.Count()).Take(8))
            Ahead(kind.Key, kind);
    }
}
