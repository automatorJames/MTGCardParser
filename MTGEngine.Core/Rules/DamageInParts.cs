namespace MTGEngine.Core;

/// <summary>
/// What one source deals in the parts of one effect ("deals 1 damage to each nonblack creature and an additional 1 damage to each green
/// creature", Kaervek's Hex; "2 damage to any target and 1 damage to each nonartifact creature target opponent controls", Seismic Wave):
/// it is dealt at once, so what is named in two parts is dealt damage one time, the sum of both.
/// </summary>
sealed class DamageInParts
{
    readonly List<(ObjectId? Source, TargetRef Target, int Amount)> _parts = [];

    public void Add(ObjectId? source, TargetRef target, int amount)
    {
        var at = _parts.FindIndex(x => x.Source == source && x.Target == target);
        if (at < 0)
            _parts.Add((source, target, amount));
        else
            _parts[at] = (source, target, _parts[at].Amount + amount);
    }

    /// <summary>Deals it all, each with <paramref name="deal"/>.</summary>
    public void Deal(Action<ObjectId?, TargetRef, int> deal)
    {
        foreach (var (source, target, amount) in _parts)
            deal(source, target, amount);
    }
}
