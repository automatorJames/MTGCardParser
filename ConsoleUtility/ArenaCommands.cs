using System.Diagnostics;
using MTGEngine.Agents;
using MTGEngine.Agents.Search;
using MTGEngine.Core;

namespace ConsoleUtility;

/// <summary>
/// <c>arena rules.jsonl [pairs] [seed] [rollouts] [horizon] [combat]</c>: the searching agent against the random agent over
/// random corpus deck pairs. Each pair is played twice, the search agent taking each deck once and each seat once, so
/// neither a better deck nor going first favours either side. The search agent's other decisions (targets, attackers,
/// blockers) are the random agent's, but for the attack and block plans it searches unless <c>combat</c> is 0.
/// </summary>
static class ArenaCommands
{
    public static void Run(string rulesPath, int pairs, int seed, int rollouts, int horizon, bool combat)
    {
        var decks = new CorpusDecks(rulesPath);
        int wins = 0, losses = 0, draws = 0, failed = 0;
        var searched = 0;
        var searchSeconds = 0.0;
        var rolloutCount = 0;
        var failedRollouts = 0;
        var clock = Stopwatch.StartNew();
        for (var p = 0; p < pairs; p++)
        {
            var pairSeed = seed + p;
            var (a, b) = (decks.For(pairSeed)[0], decks.For(pairSeed)[1]);
            var line = $"pair {p + 1,3}:";
            // Game one: the search agent first, with deck A. Game two: the random agent first, with deck A; the search agent second, with deck B.
            foreach (var searchFirst in new[] { true, false })
            {
                var search = new SearchAgent(new RandomAgent(pairSeed * 2 + 1), new SearchOptions(Rollouts: rollouts, Horizon: horizon, Seed: pairSeed, Combat: combat));
                var random = new RandomAgent(pairSeed * 2 + 2);
                IDecisionMaker[] agents = searchFirst ? [search, random] : [random, search];
                var searchSeat = new PlayerId(searchFirst ? 0 : 1);
                // Deck A always sits first, so each agent plays deck A going first once and deck B going second once.
                var game = Game.Start([a, b], agents, pairSeed);
                string outcome;
                try
                {
                    game.Run(maxTurns: 25);
                    outcome = game.State.Winner == searchSeat ? "won" : game.State.Winner is null ? "drew" : "lost";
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
                searched += search.Stats.Searched;
                searchSeconds += search.Stats.Seconds;
                rolloutCount += search.Stats.Rollouts;
                failedRollouts += search.Stats.FailedRollouts;
                line += $"  {(searchFirst ? "first" : "second")} {outcome} on turn {game.State.Turn} ({search.Stats.Searched} searches, {search.Stats.Seconds:N0} s)";
            }
            Console.WriteLine(line);
        }

        var decided = wins + losses;
        var rate = decided == 0 ? 0 : wins / (double)decided;
        var (low, high) = Wilson(wins, decided);
        Console.WriteLine($"Search ({rollouts} rollouts, horizon {horizon}, combat plans {(combat ? "on" : "off")}) against random, {pairs * 2} games: {wins} won, {losses} lost, {draws} drawn at the turn limit, {failed} threw.");
        Console.WriteLine($"Win rate of decided games {rate:P1} (95% interval {low:P1} to {high:P1}).");
        Console.WriteLine($"{searched:N0} searched decisions, {searchSeconds / Math.Max(1, searched) * 1000:N0} ms each; {rolloutCount:N0} rollouts, {failedRollouts:N0} failed; {clock.Elapsed.TotalMinutes:N1} min in all");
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
