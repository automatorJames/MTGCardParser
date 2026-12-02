using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;
using MTGEngine.Core;

namespace ConsoleUtility;

/// <summary>
/// <c>searchtrace rules.jsonl [decks=premodern] [seed=1] [maxturns=40]</c>: one game of the search agent against the
/// heuristic agent on a deck pair, printing each searched decision: the turn, step, life totals, and the candidates with
/// their rollouts and win chances, best first. For reading what the search spends its time on and where it goes wrong.
/// </summary>
static class TraceCommands
{
    public static void SearchTrace(string rulesPath, IEnumerable<string> settings)
    {
        var options = settings.Select(x => x.Split('=', 2)).Where(x => x.Length == 2).ToDictionary(x => x[0], x => x[1]);
        int Number(string key, int fallback) => int.TryParse(options.GetValueOrDefault(key), out var value) ? value : fallback;
        var seed = Number("seed", 1);
        var decks = ArenaCommands.DeckPairs(rulesPath, options.GetValueOrDefault("decks", "premodern"), true, seed, 1)[0];
        var search = new SearchAgent(new HeuristicAgent(seed), new SearchOptions(Seed: seed, RolloutPolicy: s => new HeuristicAgent(s)));
        var traced = new Tracer(search);
        var game = Game.Start(decks, [traced, new HeuristicAgent(seed + 1)], seed);
        Console.WriteLine($"search ({decks[0].PlayerName}) against heuristic ({decks[1].PlayerName})");
        try
        {
            game.Run(Number("maxturns", 40));
        }
        catch (Exception ex)
        {
            Console.WriteLine($"threw {ex.GetType().Name}: {ex.Message.Split(';')[0]}");
        }
        Console.WriteLine($"winner {game.State.Winner?.ToString() ?? "none"} on turn {game.State.Turn}; {search.Stats.Searched} searched of {search.Stats.Decisions} action choices");
    }

    sealed class Tracer(SearchAgent inner) : IGameDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => inner.Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision)
        {
            var searched = inner.Stats.Searched;
            if (Environment.GetEnvironmentVariable("TRACE_ALL") is not null && decision is ChooseAction all && game.State.ActivePlayer != decision.Player)
                Console.WriteLine($"  T{game.State.Turn} {game.State.Step} theirs, untapped lands {game.State.Battlefield.Count(o => o.Controller == decision.Player && o.Card.IsLand && !o.Tapped)} of {game.State.Battlefield.Count(o => o.Controller == decision.Player && o.Card.IsLand)}, hand {string.Join(',', game.State.Player(decision.Player).Hand.Select(h => game.State.Object(h).Card.Name))}, options: {string.Join(", ", all.Options.Select(o => o.GetType().Name))}");
            var response = inner.Decide(game, decision);
            if (inner.Stats.Searched > searched)
            {
                var s = game.State;
                Console.WriteLine($"T{s.Turn} {s.Step} {(s.ActivePlayer == decision.Player ? "mine" : "theirs")} life {s.Player(decision.Player).Life}-{s.Players.First(p => p.Id != decision.Player).Life} stack {s.Stack.Count}: "
                    + string.Join(" | ", inner.LastSearch.Select(x => $"{x.Plan} {x.WinChance:F2}/{x.Rollouts}")));
            }
            return response;
        }
    }
}
