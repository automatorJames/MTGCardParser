using System.Collections.Concurrent;

namespace ArenaMonitor.Services;

/// <summary>Every run recorded under the runs folder, read again at most once a second however many pages ask.</summary>
public sealed class RunStore(MonitorPaths paths)
{
    readonly ConcurrentDictionary<string, RunState> _runs = new();
    readonly Lock _lock = new();
    DateTime _scanned = DateTime.MinValue;

    public IReadOnlyList<RunState> All()
    {
        Scan();
        return [.. _runs.Values.OrderByDescending(x => x.Started)];
    }

    public RunState? Get(string id)
    {
        Scan();
        return _runs.GetValueOrDefault(id);
    }

    void Scan()
    {
        lock (_lock)
        {
            if (DateTime.UtcNow - _scanned < TimeSpan.FromSeconds(1))
                return;
            _scanned = DateTime.UtcNow;
            if (!Directory.Exists(paths.Runs))
                return;
            foreach (var folder in Directory.EnumerateDirectories(paths.Runs))
            {
                var id = Path.GetFileName(folder);
                if (!_runs.ContainsKey(id) && RunState.Load(folder) is { } run)
                    _runs[id] = run;
            }
            foreach (var run in _runs.Values)
                if (!Directory.Exists(run.Folder))
                    _runs.TryRemove(run.Id, out _);
                else
                    run.Refresh();
        }
    }
}
