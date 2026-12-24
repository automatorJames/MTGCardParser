namespace MTGDuel.Server.Play;

/// <summary>
/// Who is at which match: the connections that have joined one and since when none has. A match its player has left (the tab
/// closed, another page opened) is over after <see cref="Away"/>, long enough for a reload or a connection lost; one an agent
/// plays, which has no connection, after <see cref="Idle"/> without a decision.
/// </summary>
public sealed class MatchPresence
{
    public static readonly TimeSpan Away = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan Idle = TimeSpan.FromHours(1);

    readonly object _lock = new();
    readonly HashSet<(string Connection, string Match)> _joined = [];
    readonly Dictionary<string, DateTime> _leftUtc = [];

    /// <summary>A match begun (or taken up again after a restart): its player has yet to join.</summary>
    public void Began(string match, DateTime now)
    {
        lock (_lock)
            _leftUtc.TryAdd(match, now);
    }

    public void Joined(string connection, string match)
    {
        lock (_lock)
        {
            _joined.Add((connection, match));
            _leftUtc.Remove(match);
        }
    }

    /// <summary>The connection left the match, or (none given) every match it had joined: it closed.</summary>
    public void Left(string connection, string match, DateTime now)
    {
        lock (_lock)
            foreach (var gone in _joined.Where(x => x.Connection == connection && (match is null || x.Match == match)).ToList())
            {
                _joined.Remove(gone);
                if (!_joined.Any(x => x.Match == gone.Match))
                    _leftUtc[gone.Match] = now;
            }
    }

    public void Forget(string match)
    {
        lock (_lock)
        {
            _joined.RemoveWhere(x => x.Match == match);
            _leftUtc.Remove(match);
        }
    }

    /// <summary>Whether anyone is at the match now.</summary>
    public bool Here(string match)
    {
        lock (_lock)
            return _joined.Any(x => x.Match == match);
    }

    /// <summary>Whether the match was left so lately that its player may be coming back (a reload as the server stops).</summary>
    public bool JustLeft(string match, DateTime now)
    {
        lock (_lock)
            return _leftUtc.TryGetValue(match, out var left) && now - left < Away;
    }

    /// <summary>Whether the match has been left for good: nobody at it for long enough, nor an agent playing it (<paramref name="playtested"/>, its last decision at <paramref name="active"/>).</summary>
    public bool Abandoned(string match, bool playtested, DateTime active, DateTime now)
    {
        lock (_lock)
            return _leftUtc.TryGetValue(match, out var left) && now - left > Away && (!playtested || now - active > Idle);
    }
}
