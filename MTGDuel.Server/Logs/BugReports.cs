using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MTGDuel.Server.Logs;

/// <summary>
/// What a player writes about a bug, from the duel screen: a title, what happened, its kind (one of
/// <see cref="BugReportKinds"/>) and whatever the screen knew at the time (the card under the pointer, what was
/// selected), as it sent it.
/// </summary>
public sealed record BugReportInput(string Title, string Description, string Category, JsonElement? Client);

/// <summary>
/// The three kinds of report a playtester files. Not all are bugs, but each goes to a different place: the engine
/// (the rules were applied wrongly, or something legal couldn't be done), the bot (a poor decision, such as an instant
/// cast in its main phase for no reason) and the duel screen (it showed, asked or allowed something wrongly, or can't
/// do something it should).
/// </summary>
public static class BugReportKinds
{
    public const string Engine = "engine";
    public const string Bot = "bot";
    public const string Interface = "interface";
    /// <summary>What is wrong in a larger game around the duels: only that game files these, and a duel's own dialog doesn't offer it.</summary>
    public const string World = "world";

    public static readonly IReadOnlyList<string> All = [Engine, Bot, Interface];

    /// <summary>The kind named (any case), or null when there is no such kind.</summary>
    public static string Parse(string kind) => All.Append(World).FirstOrDefault(x => string.Equals(x, kind?.Trim(), StringComparison.OrdinalIgnoreCase));

    public static string Label(string kind) => kind switch
    {
        Engine => "Engine bug",
        Bot => "Bot play",
        Interface => "Duel interface",
        World => "The world",
        _ => kind,
    };
}

/// <summary>A saved report: its file name in the reports folder.</summary>
public sealed record BugReportSaved(string File, string LogCopy);

/// <summary>
/// A report as the list shows it. <see cref="Status"/>: "open"; "addressed" once the work it asked for is done
/// (<see cref="Resolution"/> says what was done); "notabug" when looked into and nothing needed changing (the resolution
/// says why); "reopened" when the player finds an addressed one isn't, with an optional <see cref="ReopenNote"/>.
/// </summary>
public sealed record BugReportSummary(string File, string Title, string Category, string MatchId, int GameNumber, int Turn, DateTime CreatedUtc,
    string Description = null, string Status = BugReports.Open, string Resolution = null, DateTime? UpdatedUtc = null, string ReopenNote = null, string Source = null);

/// <summary>
/// A player's changes to a report they filed: its words, its kind, and optionally its status (with a note when reopening).
/// No status: an addressed or not-a-bug report the player edits is reopened, an open one stays as it is.
/// </summary>
public sealed record BugReportEdit(string Title, string Description, string Category, string Status = null, string Note = null);

/// <summary>
/// Bug reports bound to the game state they're about: each is one JSON file in the reports folder holding the
/// player's words, the game's header (seed, decks, engine commit: enough to play it again), the exact position (the
/// decision and event counts the log had reached), the whole state as a reveal-all view, the reporter's own view and
/// prompt, the recent log lines and raw events; beside it a copy of the game's log up to that moment. Replaying the
/// log to the report's decision count puts the engine exactly where the player was.
/// </summary>
public static class BugReports
{
    public const string Open = "open", Addressed = "addressed", NotABug = "notabug", Reopened = "reopened";

    /// <summary>Every status, in the order the dialog offers them.</summary>
    public static readonly IReadOnlyList<string> Statuses = [Open, Reopened, Addressed, NotABug];

    /// <summary>Whether a report in <paramref name="status"/> has been closed (worked, or judged not a bug).</summary>
    public static bool Closed(string status) => status is Addressed or NotABug;

    static readonly JsonSerializerOptions Json = EventJson.Options;

    /// <param name="decisions">When given, the log copy ends before the decision after this many (a report bound to an earlier moment than the game's).</param>
    public static BugReportSaved Write(string folder, JsonObject report, string matchId, int gameNumber, int turn, string logPath, int? decisions = null)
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
            if (decisions is int limit)
            {
                using var reader = new StreamReader(source, new UTF8Encoding(false));
                using var writer = new StreamWriter(target, new UTF8Encoding(false));
                var seen = 0;
                while (reader.ReadLine() is { } line)
                {
                    if (line.StartsWith("{\"type\":\"decision\"", StringComparison.Ordinal) && seen++ >= limit)
                        break;
                    writer.WriteLine(line);
                }
            }
            else
                source.CopyTo(target);
            report["logCopy"] = Path.GetFileName(copy);
        }
        File.WriteAllText(path, report.ToJsonString(new JsonSerializerOptions(Json) { WriteIndented = true }), new UTF8Encoding(false));
        return new BugReportSaved(Path.GetFileName(path), copy is null ? null : Path.GetFileName(copy));
    }

    /// <summary>
    /// How many decisions a game's log holds before the event <paramref name="logIndex"/>: replaying that many answers
    /// reaches the decision just after it. Read from the log's lines alone (each "events" line says the index it starts from).
    /// </summary>
    public static int DecisionsBefore(string logPath, int logIndex)
    {
        var decisions = 0;
        var atCovering = 0;
        using var stream = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream, new UTF8Encoding(false));
        while (reader.ReadLine() is { } line)
        {
            if (line.StartsWith("{\"type\":\"decision\"", StringComparison.Ordinal))
                decisions++;
            else if (line.StartsWith("{\"type\":\"events\",\"from\":", StringComparison.Ordinal))
            {
                var start = "{\"type\":\"events\",\"from\":".Length;
                var end = start;
                while (end < line.Length && char.IsAsciiDigit(line[end]))
                    end++;
                if (!int.TryParse(line.AsSpan(start, end - start), out var from) || from > logIndex)
                    break;
                atCovering = decisions;
            }
        }
        return atCovering;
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
                list.Add(Summary(path, node));
            }
            catch (Exception ex) when (ex is JsonException or IOException or InvalidOperationException or FormatException)
            {
                // A file that isn't a report is passed over.
            }
        }
        return list.OrderByDescending(x => x.CreatedUtc).ToList();
    }

    static BugReportSummary Summary(string path, JsonObject node) =>
        new(Path.GetFileName(path), (string)node["title"], (string)node["category"], (string)node["position"]?["matchId"],
            (int?)node["position"]?["gameNumber"] ?? 0, (int?)node["position"]?["turn"] ?? 0, (DateTime?)node["createdUtc"] ?? File.GetCreationTimeUtc(path),
            (string)node["description"], (string)node["status"] ?? Open, (string)node["resolution"], (DateTime?)node["updatedUtc"], (string)node["reopenNote"], (string)node["source"]);

    /// <summary>The report file named, if it's one in <paramref name="folder"/> (no paths).</summary>
    static string PathOf(string folder, string name) =>
        name.IndexOfAny(['/', '\\']) < 0 && name.EndsWith(".json", StringComparison.Ordinal) && File.Exists(Path.Combine(folder, name)) ? Path.Combine(folder, name) : null;

    /// <summary>
    /// The player's edit of a report: new words and kind. An addressed report is opened again (what was done no longer
    /// answers it); its earlier resolution is kept as history. Null when there's no such report.
    /// </summary>
    public static BugReportSummary Edit(string folder, string name, BugReportEdit edit)
    {
        if (PathOf(folder, name) is not { } path)
            return null;
        var kind = BugReportKinds.Parse(edit.Category)
            ?? throw new ArgumentException($"Choose what kind of report this is: {string.Join(", ", BugReportKinds.All.Select(BugReportKinds.Label))}.");
        var node = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        node["title"] = string.IsNullOrWhiteSpace(edit.Title) ? "(untitled)" : edit.Title.Trim();
        node["description"] = edit.Description ?? "";
        node["category"] = kind;
        node["updatedUtc"] = DateTime.UtcNow;
        var was = (string)node["status"] ?? Open;
        var status = edit.Status is null ? Closed(was) ? Reopened : was
            : Statuses.Contains(edit.Status) ? edit.Status : throw new ArgumentException($"A report's status is one of: {string.Join(", ", Statuses)}.");
        if (status == Reopened && !Closed(was) && was != Reopened)
            throw new ArgumentException("Only an addressed report, or one marked not a bug, can be reopened.");
        Move(node, was, status, note: edit.Note, resolution: null);
        File.WriteAllText(path, node.ToJsonString(new JsonSerializerOptions(Json) { WriteIndented = true }), new UTF8Encoding(false));
        return Summary(path, node);
    }

    /// <summary>
    /// A report's status from <paramref name="was"/> to <paramref name="status"/>. Leaving a closed status keeps what was
    /// said then under "history"; reopening keeps the player's note (none clears it); closing records the resolution.
    /// </summary>
    static void Move(JsonObject node, string was, string status, string note, string resolution)
    {
        if (Closed(was) && !Closed(status))
        {
            var history = node["history"] as JsonArray ?? [];
            history.Add(new JsonObject { ["fromStatus"] = was, ["toStatus"] = status, ["atUtc"] = DateTime.UtcNow, ["resolution"] = (string)node["resolution"], ["note"] = status == Reopened && !string.IsNullOrWhiteSpace(note) ? note.Trim() : null });
            node["history"] = history;
            node.Remove("resolution");
        }
        if (status == Reopened)
        {
            if (was != Reopened || note is not null)
                node["reopenNote"] = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        }
        else
            node.Remove("reopenNote");
        if (Closed(status) && resolution is not null)
            node["resolution"] = resolution;
        node["status"] = status;
    }

    /// <summary>Sets a report's status (addressed or not a bug with what was done or why; reopened with a note).</summary>
    public static BugReportSummary SetStatus(string folder, string name, string status, string resolution)
    {
        if (PathOf(folder, name) is not { } path)
            return null;
        if (!Statuses.Contains(status))
            throw new ArgumentException($"A report's status is one of: {string.Join(", ", Statuses)}.");
        var node = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        Move(node, (string)node["status"] ?? Open, status, note: status == Reopened ? resolution : null, resolution: Closed(status) ? resolution : null);
        node["updatedUtc"] = DateTime.UtcNow;
        File.WriteAllText(path, node.ToJsonString(new JsonSerializerOptions(Json) { WriteIndented = true }), new UTF8Encoding(false));
        return Summary(path, node);
    }

    public static JsonNode Node<T>(T value) => JsonSerializer.SerializeToNode(value, Json);
}
