using System.Diagnostics;
using MTGEngine.Agents;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;
using MTGEngine.Core;

namespace ConsoleUtility;

/// <summary>
/// <c>arena rules.jsonl [a=search] [b=random] [pairs=20] [seed=1] [rollouts=48] [horizon=1] [combat=1] [maxturns=40] [coherent=1]</c>:
/// agent A against agent B over random corpus deck pairs. Each pair is played twice, each agent taking each deck once
/// and each seat once, so neither a better deck nor going first favours either side. Agents:
/// <list type="bullet">
/// <item><c>random</c>: <see cref="RandomAgent"/>.</item>
/// <item><c>heuristic</c>: <see cref="HeuristicAgent"/>.</item>
/// <item><c>search</c>: <see cref="SearchAgent"/> with heuristic rollouts and a heuristic fallback.</item>
/// <item><c>search-random</c>: <see cref="SearchAgent"/> with random rollouts and a random fallback.</item>
/// </list>
/// Decks are two-color and castable (<see cref="CorpusDecks.Coherent"/>) unless <c>coherent=0</c>. A game still going at
/// <c>maxturns</c> is drawn; the score counts a draw as half a win.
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
        var search = new SearchOptions(Rollouts: Number("rollouts", 48), Horizon: Number("horizon", 1), Combat: Number("combat", 1) != 0);

        IDecisionMaker Make(string kind, int agentSeed) =>
            kind switch
            {
                "random" => new RandomAgent(agentSeed),
                "heuristic" => new HeuristicAgent(agentSeed),
                // heuristic:x attacks with each creature its sensible plan leaves out with chance x.
                _ when kind.StartsWith("heuristic:") => new HeuristicAgent(agentSeed, extraAttackerChance: double.Parse(kind[10..], System.Globalization.CultureInfo.InvariantCulture)),
                "search" => new SearchAgent(new HeuristicAgent(agentSeed), search with { Seed = agentSeed, RolloutPolicy = s => new HeuristicAgent(s) }),
                "search-random" => new SearchAgent(new RandomAgent(agentSeed), search with { Seed = agentSeed }),
                _ => throw new ArgumentException($"unknown agent {kind}: random, heuristic, search or search-random"),
            };

        var decks = new CorpusDecks(rulesPath);
        int wins = 0, losses = 0, draws = 0, failed = 0;
        var stats = new SearchStats();
        var clock = Stopwatch.StartNew();
        for (var p = 0; p < pairs; p++)
        {
            var pairSeed = seed + p;
            var deckPair = Number("coherent", 1) != 0 ? decks.Coherent(pairSeed) : decks.For(pairSeed);
            var line = $"pair {p + 1,3}:";
            // Deck A always sits first, so each agent plays deck A going first once and deck B going second once.
            foreach (var aFirst in new[] { true, false })
            {
                var agentA = Make(a, pairSeed * 2 + 1);
                var agentB = Make(b, pairSeed * 2 + 2);
                IDecisionMaker[] agents = aFirst ? [agentA, agentB] : [agentB, agentA];
                var seatA = new PlayerId(aFirst ? 0 : 1);
                var game = Game.Start(deckPair, agents, pairSeed);
                string outcome;
                try
                {
                    game.Run(maxTurns);
                    outcome = game.State.Winner == seatA ? "won" : game.State.Winner is null ? "drew" : "lost";
                }
                catch (Exception ex)
                {
                    outcome = $"threw ({ex.GetType().Name})";
                }
                switch (outcome)
                {
                    case "won": wins++; break;
                    case "lost": losses++; break;
                    case "drew": draws++; break;
                    default: failed++; break;
                }
                foreach (var searcher in new[] { agentA, agentB }.OfType<SearchAgent>())
                {
                    stats.Searched += searcher.Stats.Searched;
                    stats.Seconds += searcher.Stats.Seconds;
                    stats.Rollouts += searcher.Stats.Rollouts;
                    stats.FailedRollouts += searcher.Stats.FailedRollouts;
                }
                line += $"  A {(aFirst ? "first" : "second")} {outcome} on turn {game.State.Turn}";
            }
            Console.WriteLine(line);
        }

        var games = wins + losses + draws;
        var decided = wins + losses;
        var (low, high) = Wilson(wins, decided);
        Console.WriteLine($"A = {a} against B = {b}{(a.StartsWith("search") || b.StartsWith("search") ? $" (rollouts {search.Rollouts}, horizon {search.Horizon}, combat plans {(search.Combat ? "on" : "off")})" : "")}, {pairs * 2} games to turn {maxTurns}:");
        Console.WriteLine($"  A won {wins}, lost {losses}, drew {draws}; {failed} threw.");
        Console.WriteLine($"  Score {(games == 0 ? 0 : (wins + draws / 2.0) / games):P1} (draws half); decided games won {(decided == 0 ? 0 : wins / (double)decided):P1} (95% interval {low:P1} to {high:P1}).");
        if (stats.Searched > 0)
            Console.WriteLine($"  {stats.Searched:N0} searched decisions, {stats.Seconds / stats.Searched * 1000:N0} ms each; {stats.Rollouts:N0} rollouts, {stats.FailedRollouts:N0} failed.");
        Console.WriteLine($"  {clock.Elapsed.TotalMinutes:N1} min");
    }

    /// <summary>The Wilson score interval for a proportion, at 95%.</summary>
    static (double Low, double High) Wilson(int successes, int trials)
    {
        if (trials == 0)
            return (0, 1);
        const double Z = 1.96;
        var p = successes / (double)trials;
        var denominator = 1 + Z * Z / trials;
        var centre = (p + Z * Z / (2 * trials)) / denominator;
        var half = Z * Math.Sqrt(p * (1 - p) / trials + Z * Z / (4.0 * trials * trials)) / denominator;
        return (centre - half, centre + half);
    }
}
