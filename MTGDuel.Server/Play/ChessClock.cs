using System.Diagnostics;
using MTGDuel.Server.Views;

namespace MTGDuel.Server.Play;

/// <summary>A seat's game clock: it runs while the seat is deciding (a human choosing, a bot thinking), MTGO style.</summary>
public sealed class ChessClock(TimeSpan total)
{
    readonly Stopwatch _running = new();
    readonly Lock _lock = new();
    long _usedMs;

    public long RemainingMs
    {
        get
        {
            lock (_lock)
                return (long)total.TotalMilliseconds - _usedMs - _running.ElapsedMilliseconds;
        }
    }

    public bool Expired => RemainingMs <= 0;

    public void Start()
    {
        lock (_lock)
            _running.Restart();
    }

    public void Stop()
    {
        lock (_lock)
        {
            if (!_running.IsRunning)
                return;
            _usedMs += _running.ElapsedMilliseconds;
            _running.Reset();
        }
    }

    public ClockView View()
    {
        lock (_lock)
            return new ClockView(Math.Max(0, (long)total.TotalMilliseconds - _usedMs - _running.ElapsedMilliseconds), _running.IsRunning);
    }
}
