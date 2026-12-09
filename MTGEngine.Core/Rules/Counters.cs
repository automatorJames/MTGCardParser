namespace MTGEngine.Core;

/// <summary>
/// Counters as the rules treat them apart from any one card: +1/+1 and -1/-1 counters on the same permanent cancel out
/// (704.5q).
/// </summary>
public sealed partial class Game
{
    /// <summary>
    /// 704.5q: a permanent with both +1/+1 and -1/-1 counters on it has N of each removed, N the smaller of the two
    /// numbers. Whether anything changed.
    /// </summary>
    bool AnnihilateCounters()
    {
        var changed = false;
        foreach (var obj in State.Battlefield.Where(x => x.CountersOf("+1/+1") > 0 && x.CountersOf("-1/-1") > 0).ToList())
        {
            var both = Math.Min(obj.CountersOf("+1/+1"), obj.CountersOf("-1/-1"));
            Emit(new CountersChanged(obj.Id, "+1/+1", -both));
            Emit(new CountersChanged(obj.Id, "-1/-1", -both));
            changed = true;
        }
        return changed;
    }
}
