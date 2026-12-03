namespace ArenaMonitor.Services;

/// <summary>
/// An arena's standing from its finished games, worked out as the arena itself does (ConsoleUtility's ArenaCommands):
/// A's score, the share of decided games A won with its 95% interval, and the deck pairs (each pair is both agents
/// playing both decks) one side took both games of, with the 99% interval the arena's early stop watches.
/// </summary>
public sealed class ArenaStats
{
    public int Games { get; }
    public int Total { get; }
    public int Wins { get; }
    public int Losses { get; }
    public int Draws { get; }
    public int Threw { get; }
    public double Score => Wins + Losses + Draws == 0 ? 0.5 : (Wins + Draws / 2.0) / (Wins + Losses + Draws);
    public double WonOfDecided => Wins + Losses == 0 ? 0.5 : Wins / (double)(Wins + Losses);
    public (double Low, double High) Interval95 { get; }

    public int SweptByA { get; }
    public int SweptByB { get; }
    public int Splits { get; }
    public double PairShare => SweptByA + SweptByB == 0 ? 0.5 : SweptByA / (double)(SweptByA + SweptByB);
    public (double Low, double High) PairInterval99 { get; }
    /// <summary>What the early stop needs: at least ten pairs one side took, and the 99% interval clear of 50%.</summary>
    public bool Settled => SweptByA + SweptByB >= 10 && (PairInterval99.Low > 0.5 || PairInterval99.High < 0.5);

    public IReadOnlyList<(string Deck, double Points, int Games)> ByDeck { get; }
    public IReadOnlyList<(string Machine, int Games, double MeanWall, double Share)> ByMachine { get; }
    public int Searched { get; }
    public double SearchSeconds { get; }
    public long Rollouts { get; }
    /// <summary>Games a minute over the last ten minutes of the run (or all of it, if shorter).</summary>
    public double RecentRate { get; }
    public IReadOnlyList<(string Error, int Count)> Errors { get; }

    public ArenaStats(RunState run)
    {
        var games = run.Games;
        Games = games.Count;
        Total = run.TotalGames;
        foreach (var g in games)
            switch (g.Outcome)
            {
                case "won": Wins++; break;
                case "lost": Losses++; break;
                case "drew": Draws++; break;
                default: Threw++; break;
            }
        Interval95 = Wilson(Wins, Wins + Losses, 1.96);

        var byGame = games.GroupBy(x => x.Game).ToDictionary(x => x.Key, x => x.First());
        for (var p = 0; p < Total / 2; p++)
            if (byGame.TryGetValue(2 * p, out var first) && byGame.TryGetValue(2 * p + 1, out var second) && first.Points is { } x && second.Points is { } y)
            {
                if (x + y == 2) SweptByA++;
                else if (x + y == 0) SweptByB++;
                else Splits++;
            }
        PairInterval99 = Wilson(SweptByA, SweptByA + SweptByB, 2.576);

        ByDeck = games.Where(x => x.Points is not null).GroupBy(x => x.Deck)
            .Select(x => (x.Key, x.Sum(y => y.Points!.Value), x.Count()))
            .OrderByDescending(x => x.Item2 / x.Item3).ToList();
        ByMachine = games.GroupBy(x => x.Machine)
            .Select(x => (x.Key, x.Count(), x.Average(y => y.Wall), x.Count() / (double)Math.Max(1, Games)))
            .OrderByDescending(x => x.Item2).ToList();
        Searched = games.Sum(x => x.Searched);
        SearchSeconds = games.Sum(x => x.Seconds);
        Rollouts = games.Sum(x => (long)x.Rollouts);
        Errors = games.Where(x => x.Error is not null).GroupBy(x => x.Error!).Select(x => (x.Key, x.Count())).OrderByDescending(x => x.Item2).ToList();

        if (games.Count > 0)
        {
            var last = games.Max(x => x.T);
            var window = Math.Min(600, last);
            var recent = games.Count(x => x.T >= last - window);
            RecentRate = window <= 0 ? 0 : recent / (window / 60);
        }
    }

    /// <summary>
    /// After each decided game, in the order they finished: how many were decided, the share A won, and its 95%
    /// interval. The run's story as it went: where it started, and how the interval closed in.
    /// </summary>
    public static List<(int Decided, double Share, double Low, double High, GameRecord Game)> Trajectory(RunState run)
    {
        var points = new List<(int, double, double, double, GameRecord)>();
        int wins = 0, decided = 0;
        foreach (var g in run.Games.OrderBy(x => x.T))
        {
            if (g.Outcome is not ("won" or "lost"))
                continue;
            decided++;
            if (g.Outcome == "won")
                wins++;
            var (low, high) = Wilson(wins, decided, 1.96);
            points.Add((decided, wins / (double)decided, low, high, g));
        }
        return points;
    }

    /// <summary>The Wilson score interval for a proportion.</summary>
    public static (double Low, double High) Wilson(int successes, int trials, double z)
    {
        if (trials == 0)
            return (0, 1);
        var p = successes / (double)trials;
        var denominator = 1 + z * z / trials;
        var centre = (p + z * z / (2 * trials)) / denominator;
        var half = z * Math.Sqrt(p * (1 - p) / trials + z * z / (4.0 * trials * trials)) / denominator;
        return (centre - half, centre + half);
    }
}
