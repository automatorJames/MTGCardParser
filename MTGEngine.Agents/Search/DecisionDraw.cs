namespace MTGEngine.Agents.Search;

/// <summary>
/// Which of a player's decisions in a game are taken, each with the chance it had, so that those taken can stand for all (one over the chance is what each counts for).
/// With <c>share</c>, each by a draw of its own. With <c>perTurn</c>, one at most of each turn, as a choice put off tends to come back within it: of the turns, that share, and in each of those one of the
/// decisions, any as likely as any other. How many there are is known only when the turn is over, so the one held is given up for the k-th with the chance 1/k, and whichever is held last had the chance 1/n.
/// </summary>
/// <param name="taken">Is told of each decision taken, with its chance: with <paramref name="perTurn"/> when its turn is over.</param>
public sealed class DecisionDraw<T>(Random drawn, double share, double perTurn, Action<T, double> taken)
{
    T _held;
    bool _holds, _wanted;
    int _turn = -1, _met;

    /// <summary>A decision comes up; <paramref name="take"/> is called only if it is held.</summary>
    public void Meet(int turn, Func<T> take)
    {
        if (perTurn <= 0)
        {
            if (drawn.NextDouble() < share)
                taken(take(), share);
            return;
        }
        if (turn != _turn)
        {
            TurnOver();
            (_turn, _met, _wanted) = (turn, 0, drawn.NextDouble() < perTurn);
        }
        if (_wanted && drawn.Next(++_met) == 0)
            (_held, _holds) = (take(), true);
    }

    /// <summary>The turn is over, or the game.</summary>
    public void TurnOver()
    {
        if (_holds)
            taken(_held, perTurn / _met);
        (_held, _holds) = (default, false);
    }
}
