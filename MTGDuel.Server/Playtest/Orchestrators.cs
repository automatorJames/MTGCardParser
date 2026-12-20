using System.Text;
using System.Text.Json;

namespace MTGDuel.Server.Playtest;

/// <summary>
/// What an orchestrator says about itself: a coding agent running the playtest/bugfix loop (PLAYTEST-LOOP.md), typically a
/// Claude Code session, that starts batches, triages their reports and fixes them. <see cref="Activity"/> is what it's
/// doing now ("running batch 1024", "fixing round 1024", "publishing"); <see cref="StaleAfterSeconds"/> how long without
/// a word before the dashboard calls it stale (a fix can take a while: the default is 20 minutes).
/// </summary>
public sealed record OrchestratorPost(string Name, string Platform = null, string Model = null, string Activity = null, int? StaleAfterSeconds = null,
    bool SignOff = false);

/// <summary>An orchestrator as the dashboard shows it. <see cref="State"/>: active, stale (no word within its time), or signed off.</summary>
public sealed record Orchestrator(string Name, string Platform, string Model, string Activity, DateTime FirstSeenUtc, DateTime LastSeenUtc, int StaleAfterSeconds,
    DateTime? SignedOffUtc = null, IReadOnlyList<RunEvent> Recent = null)
{
    public string State => SignedOffUtc is not null ? "signed-off" : DateTime.UtcNow - LastSeenUtc > TimeSpan.FromSeconds(StaleAfterSeconds) ? "stale" : "active";
}

/// <summary>
/// The orchestrators that registered (POST /api/playtest/orchestrator), each by name, with a heartbeat: every post is one,
/// and a change of activity is kept in its recent list. Kept in orchestrators.json in the runs folder, so a restart of the
/// server doesn't forget them. One signed off, or silent for a day, is dropped from the list.
/// </summary>
public sealed class Orchestrators(DuelSettings settings)
{
    public const int DefaultStaleAfterSeconds = 1200;
    readonly Lock _lock = new();
    Dictionary<string, Orchestrator> _all;

    string PathOf => Path.Combine(settings.PlaytestRunsFolder, "orchestrators.json");

    Dictionary<string, Orchestrator> Loaded()
    {
        if (_all is not null)
            return _all;
        _all = new(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (File.Exists(PathOf))
                foreach (var x in JsonSerializer.Deserialize<List<Orchestrator>>(File.ReadAllText(PathOf), PlaytestRuns.Json) ?? [])
                    _all[x.Name] = x;
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
        }
        return _all;
    }

    void Save()
    {
        try
        {
            Directory.CreateDirectory(settings.PlaytestRunsFolder);
            File.WriteAllText(PathOf + ".tmp", JsonSerializer.Serialize(_all.Values.ToList(), PlaytestRuns.Json), new UTF8Encoding(false));
            File.Move(PathOf + ".tmp", PathOf, overwrite: true);
        }
        catch (IOException)
        {
        }
    }

    public Orchestrator Post(OrchestratorPost post)
    {
        if (string.IsNullOrWhiteSpace(post.Name) || post.Name.Length > 100)
            throw new ArgumentException("An orchestrator needs a name (up to 100 characters).");
        var now = DateTime.UtcNow;
        lock (_lock)
        {
            var all = Loaded();
            var name = post.Name.Trim();
            all.TryGetValue(name, out var was);
            // Coming back after signing off starts afresh.
            if (was?.SignedOffUtc is not null && !post.SignOff)
                was = null;
            var activity = post.Activity?.Trim() is { Length: > 0 } said ? said : was?.Activity;
            var recent = (was?.Recent ?? []).ToList();
            if (activity is not null && activity != was?.Activity)
                recent.Add(new RunEvent(now, activity));
            if (post.SignOff)
                recent.Add(new RunEvent(now, "signed off"));
            var now2 = new Orchestrator(name, post.Platform ?? was?.Platform, post.Model ?? was?.Model, activity, was?.FirstSeenUtc ?? now, now,
                Math.Clamp(post.StaleAfterSeconds ?? was?.StaleAfterSeconds ?? DefaultStaleAfterSeconds, 30, 86_400), post.SignOff ? now : null, recent.TakeLast(20).ToList());
            all[name] = now2;
            Save();
            return now2;
        }
    }

    public IReadOnlyList<Orchestrator> All()
    {
        lock (_lock)
        {
            var all = Loaded();
            var old = all.Values.Where(x => DateTime.UtcNow - x.LastSeenUtc > TimeSpan.FromDays(1)).Select(x => x.Name).ToList();
            foreach (var name in old)
                all.Remove(name);
            if (old.Count > 0)
                Save();
            return all.Values.OrderByDescending(x => x.LastSeenUtc).ToList();
        }
    }
}
