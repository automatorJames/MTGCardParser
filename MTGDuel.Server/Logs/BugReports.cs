using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MTGDuel.Server.Logs;

/// <summary>
/// What a player writes about a bug, from the duel screen: a title, what happened, a category (rules, interface, bot,
/// other) and whatever the screen knew at the time (the card under the pointer, what was selected), as it sent it.
/// </summary>
public sealed record BugReportInput(string Title, string Description, string Category, JsonElement? Client);

/// <summary>A saved report: its file name in the reports folder.</summary>
public sealed record BugReportSaved(string File, string LogCopy);

/// <summary>A report as the list shows it.</summary>
public sealed record BugReportSummary(string File, string Title, string Category, string MatchId, int GameNumber, int Turn, DateTime CreatedUtc);

/// <summary>
/// Bug reports bound to the game state they're about: each is one JSON file in the reports folder holding the
/// player's words, the game's header (seed, decks, engine commit: enough to play it again), the exact position (the
/// decision and event counts the log had reached), the whole state as a reveal-all view, the reporter's own view and
/// prompt, the recent log lines and raw events; beside it a copy of the game's log up to that moment. Replaying the
/// log to the report's decision count puts the engine exactly where the player was.
/// </summary>
public static class BugReports
{
    static readonly JsonSerializerOptions Json = EventJson.Options;

    public static BugReportSaved Write(string folder, JsonObject report, string matchId, int gameNumber, int turn, string logPath)
    {
        Directory.CreateDirectory(folder);
        var stem = $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{matchId}-g{gameNumber}-t{turn}";
        var path = Path.Combine(folder, stem + ".json");
        for (var n = 2; File.Exists(path); n++)
            path = Path.Combine(folder, $"{stem}-{n}.json");
        string copy = null;
        if (logPath is not null && File.Exists(logPath))
        {
            copy = Path.ChangeExtension(path, ".log.jsonl");
            // The game's writer still has the file open: read it sharing write access.
            using var source = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var target = File.Create(copy);
            source.CopyTo(target);
            report["logCopy"] = Path.GetFileName(copy);
        }
        File.WriteAllText(path, report.ToJsonString(new JsonSerializerOptions(Json) { WriteIndented = true }), new UTF8Encoding(false));
        return new BugReportSaved(Path.GetFileName(path), copy is null ? null : Path.GetFileName(copy));
    }

    public static IReadOnlyList<BugReportSummary> List(string folder)
    {
        if (!Directory.Exists(folder))
            return [];
        var list = new List<BugReportSummary>();
        foreach (var path in Directory.EnumerateFiles(folder, "*.json").Where(x => !x.EndsWith(".log.jsonl", StringComparison.Ordinal)))
        {
            try
            {
                var node = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
                list.Add(new BugReportSummary(Path.GetFileName(path), (string)node["title"], (string)node["category"], (string)node["position"]?["matchId"],
                    (int?)node["position"]?["gameNumber"] ?? 0, (int?)node["position"]?["turn"] ?? 0, (DateTime?)node["createdUtc"] ?? File.GetCreationTimeUtc(path)));
            }
            catch (Exception ex) when (ex is JsonException or IOException or InvalidOperationException or FormatException)
            {
                // A file that isn't a report is passed over.
            }
        }
        return list.OrderByDescending(x => x.CreatedUtc).ToList();
    }

    public static JsonNode Node<T>(T value) => JsonSerializer.SerializeToNode(value, Json);
}
