using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;
using MTGEngine.Core;

namespace ConsoleUtility;

/// <summary>
/// <c>searchtrace rules.jsonl [decks=premodern] [seed=1] [maxturns=40] [deck=landstill] [against=goblins] [keystops=1] [names=0] [discard=1] [scaling=1] [mulligans=0]</c>: one game of the search agent against the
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
        // deck= and against= pick the searcher's and the opponent's deck by archetype (any part of the name) in place of the
        // seed's pair, for reading how the search plays one archetype.
        if (options.ContainsKey("deck") || options.ContainsKey("against"))
        {
            var playable = NetDecks.Load(rulesPath, "decks").Where(x => x.Format == options.GetValueOrDefault("decks", "premodern") && x.Playable).ToList();
            var rng = new Random(seed);
            Deck Pick(string key, Deck fallback)
            {
                if (options.GetValueOrDefault(key) is not { } name)
                    return fallback;
                var matching = playable.Where(x => x.Archetype.Contains(name, StringComparison.OrdinalIgnoreCase)).ToList();
                return matching.Count == 0 ? throw new ArgumentException($"no playable deck matches {key}={name}") : matching[rng.Next(matching.Count)].Deck;
            }
            decks = [Pick("deck", decks[0]), Pick("against", decks[1])];
        }
        var (names, discard, scaling) = (Number("names", 1) != 0, Number("discard", 0) != 0, Number("scaling", 0) != 0);
        var search = new SearchAgent(new HeuristicAgent(seed, nameCards: names, discardOutlets: discard, scalingLands: scaling), new SearchOptions(Rollouts: Number("rollouts", 24), Seed: seed, RolloutPolicy: s => new HeuristicAgent(s, nameCards: names, discardOutlets: discard, scalingLands: scaling), Prune: Number("prune", 0) != 0, KeyStops: Number("keystops", 1) != 0, PastSkips: Number("skips", 0) != 0, HoldTricks: Number("holdtricks", 0) != 0, KeepPrior: Number("keepprior", 0) != 0));
        var traced = new Tracer(search);
        // Mulligans on, as in the arena (mulligans=0 deals the seven as they come).
        var game = Game.Start(decks, [traced, new HeuristicAgent(seed + 1)], seed, mulligans: Number("mulligans", 1) != 0);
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

        int shownTurn = -1;

        public DecisionResponse Decide(Game game, Decision decision)
        {
            var (searched, priors) = (inner.Stats.Searched, inner.Stats.PriorChoices);
            if (game.State.Turn != shownTurn)
            {
                // Once a turn, the searcher's hand and both boards (tapped permanents starred), to read the decisions against.
                shownTurn = game.State.Turn;
                var s = game.State;
                string Board(Func<PlayerId, bool> whose) => string.Join(", ", s.Battlefield.Where(o => whose(o.Controller)).Select(o => o.Card.Name + (o.Tapped ? "*" : "")));
                Console.WriteLine($"== T{s.Turn} ({(s.ActivePlayer == decision.Player ? "mine" : "theirs")}) hand: {string.Join(", ", s.Player(decision.Player).Hand.Select(h => s.Object(h).Card.Name))}");
                Console.WriteLine($"   mine: {Board(p => p == decision.Player)}");
                Console.WriteLine($"   theirs ({s.Players.First(p => p.Id != decision.Player).Hand.Count} in hand): {Board(p => p != decision.Player)}");
            }
            if (Environment.GetEnvironmentVariable("TRACE_ALL") is not null && decision is ChooseAction all && game.State.ActivePlayer != decision.Player)
                Console.WriteLine($"  T{game.State.Turn} {game.State.Step} theirs, untapped lands {game.State.Battlefield.Count(o => o.Controller == decision.Player && o.Card.IsLand && !o.Tapped)} of {game.State.Battlefield.Count(o => o.Controller == decision.Player && o.Card.IsLand)}, hand {string.Join(',', game.State.Player(decision.Player).Hand.Select(h => game.State.Object(h).Card.Name))}, options: {string.Join(", ", all.Options.Select(o => o.GetType().Name))}");
            var response = inner.Decide(game, decision);
            if (inner.Stats.Searched > searched)
            {
                var s = game.State;
                Console.WriteLine($"T{s.Turn} {s.Step} {(s.ActivePlayer == decision.Player ? "mine" : "theirs")} life {s.Player(decision.Player).Life}-{s.Players.First(p => p.Id != decision.Player).Life} stack {s.Stack.Count}: "
                    + string.Join(" | ", inner.LastSearch.Select(x => $"{x.Plan} {x.WinChance:F2}/{x.Rollouts}"))
                    + (inner.Stats.PriorChoices > priors ? " => the fallback's choice" : ""));
            }
            return response;
        }
    }
}
