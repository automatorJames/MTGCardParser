using System.Collections.Concurrent;
using System.Diagnostics;
using MTGDuel.Server.Decks;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Core;

namespace MTGWorld.Server;

/// <summary>
/// Matches among the townsfolk, that nobody watches: both sides go by rule of thumb, and it is over in seconds. Played on
/// a few threads of low priority, so that the player's own opponent has the processor to think with.
/// </summary>
public sealed class QuickGames(DeckCatalog decks, Ratings ratings)
{
    public const int Threads = 3;
    const int Turns = 60;

    /// <summary>How long a match may take before the rest of it is judged by the look of the decks.</summary>
    public TimeSpan Patience { get; init; } = TimeSpan.FromSeconds(20);

    readonly BlockingCollection<Action> _work = [];
    readonly Lock _starting = new();
    bool _started;

    /// <summary>Has something done as soon as one of the threads is free.</summary>
    public void Post(Action work)
    {
        lock (_starting)
            if (!_started)
            {
                _started = true;
                for (var n = 0; n < Threads; n++)
                    // The engine's searches go deep: the same stack as a match has.
                    new Thread(() =>
                    {
                        foreach (var next in _work.GetConsumingEnumerable())
                            try
                            {
                                next();
                            }
                            catch (Exception ex)
                            {
                                Console.WriteLine($"A table in the draft hall fell over: {ex.Message}");
                            }
                    }, 64 * 1024 * 1024) { IsBackground = true, Name = $"draft hall {n}", Priority = ThreadPriority.BelowNormal }.Start();
            }
        _work.Add(work);
    }

    /// <summary>Plays a match: who won (0 or 1), the games each won, and "played", or "judged" where time or the engine gave out.</summary>
    public (int Winner, int Won, int Lost, string How) Play(IReadOnlyList<DeckEntry> a, IReadOnlyList<DeckEntry> b, int games, Func<int, int> seed)
    {
        var clock = Stopwatch.StartNew();
        var wins = new int[2];
        var needed = games / 2 + 1;
        for (var n = 0; n < games * 2 && wins.Max() < needed && clock.Elapsed < Patience; n++)
            if (Game(a, b, seed(n), n % 2, () => clock.Elapsed > Patience) is { } winner)
                wins[winner]++;
        if (wins.Max() >= needed)
            return wins[0] > wins[1] ? (0, wins[0], wins[1], "played") : (1, wins[1], wins[0], "played");
        var best = wins[0] != wins[1] ? wins[0] > wins[1] ? 0 : 1 : Drafters.Judge(a, ratings) >= Drafters.Judge(b, ratings) ? 0 : 1;
        return (best, needed, wins[1 - best], "judged");
    }

    /// <summary>One game: which of the two won it, or null.</summary>
    public int? Game(IReadOnlyList<DeckEntry> a, IReadOnlyList<DeckEntry> b, int seed, int first, Func<bool> enough = null)
    {
        try
        {
            Deck[] both = [new("A", decks.Cards(a)), new("B", decks.Cards(b))];
            if (first == 1)
                Array.Reverse(both);
            IDecisionMaker[] agents = [new HeuristicAgent(seed), new HeuristicAgent(seed + 7919)];
            if (enough is not null)
                agents = [.. agents.Select(x => new Impatient(x, enough))];
            var game = MTGEngine.Core.Game.Start(both, agents, seed);
            game.Run(Turns);
            return game.State.Winner is { } winner ? (winner == game.State.Players[0].Id) == (first == 0) ? 0 : 1 : null;
        }
        catch (Exception)
        {
            // The engine stumbled over something, or it took too long: no game.
            return null;
        }
    }

    /// <summary>Gives up the game once it has gone on for too long.</summary>
    sealed class Impatient(IDecisionMaker inner, Func<bool> enough) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => enough() ? throw new TimeoutException() : inner.Decide(state, decision);
    }
}
