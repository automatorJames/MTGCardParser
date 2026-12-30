using System.Text.Json;
using MTGEngine.Core;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Logs;
using MTGDuel.Server.Views;

namespace MTGDuel.Server.Play;

/// <summary>
/// What a match needs to be taken up again after the server restarts (a publish of the service, a restart in Visual
/// Studio): its setup with the seed it was given, the decks as they now stand (after any sideboarding), the games it
/// has finished, and the log of the one being played. <see cref="Match"/> writes it as the match goes; the registry
/// resumes each one it finds at startup (<see cref="Hubs.MatchRegistry.Restore"/>).
/// </summary>
public sealed record MatchRecord(string Id, MatchSetup Setup, IReadOnlyList<IReadOnlyList<DeckEntry>> Main, IReadOnlyList<IReadOnlyList<DeckEntry>> Side,
    IReadOnlyList<GameResult> Games, string CurrentLog, DateTime UpdatedUtc)
{
    /// <summary>Saved by its player to go on with later ("Save and leave"): not taken up at startup, kept until they continue or delete it.</summary>
    public bool Kept { get; init; }

    /// <summary>By seat, the cards of its deck the other seat has seen (<see cref="SeatStatus.Seen"/>); null in a record from before they were kept.</summary>
    public IReadOnlyList<IReadOnlyList<string>> Seen { get; init; }

    /// <summary>A deck as its id says it ("my/dsk-curated-r-w-aggro": "dsk curated r w aggro"), or "pasted deck".</summary>
    public static string DeckName(string deckId) => string.IsNullOrEmpty(deckId) ? "pasted deck" : deckId[(deckId.IndexOf('/') + 1)..].Replace('-', ' ');
}

/// <summary>A recorded answer to give again while a resumed game is replayed, with the prompt it answered (to check the engine still asks the same).</summary>
public sealed record ResumedAnswer(int Seat, DecisionResponse Response, bool Automatic, PromptView Prompt);

/// <summary>The match records, one JSON file each in <see cref="DuelSettings.MatchesFolder"/>.</summary>
public sealed class MatchStore(string folder)
{
    static readonly JsonSerializerOptions Json = new(EventJson.Options) { WriteIndented = true };

    public string Folder => folder;

    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, object> _saving = new();

    /// <summary>
    /// Writes the record, one save of a match at a time: the game's first save and the playtest seat's (Match.MarkPlaytested)
    /// came together, shared the one temporary file, and the move failed "access denied", leaving match 7c73d8ff68 in error
    /// before its first move. A move a scanner briefly holds the file against is tried again.
    /// </summary>
    public void Save(MatchRecord record)
    {
        Directory.CreateDirectory(folder);
        var path = PathOf(record.Id);
        var temporary = path + ".tmp";
        lock (_saving.GetOrAdd(record.Id, _ => new object()))
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(record, Json));
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    File.Move(temporary, path, overwrite: true);
                    return;
                }
                catch (Exception ex) when (ex is UnauthorizedAccessException or IOException && attempt < 5)
                {
                    Thread.Sleep(50 * attempt);
                }
            }
        }
    }

    /// <summary>
    /// The server stops with someone at the match: it was in play until <paramref name="now"/>, however long ago its last move was. (A game
    /// left open for three hours without one was forgotten at the next publish, since only its log's last line was asked.)
    /// </summary>
    public void InPlayUntil(string id, DateTime now)
    {
        lock (_saving.GetOrAdd(id, _ => new object()))
            if (All().FirstOrDefault(x => x.Id == id) is { } record)
                Save(record with { UpdatedUtc = now });
    }

    /// <summary>Whether a match was last saved, moved on or in play longer than <paramref name="within"/> ago.</summary>
    public static bool LongAgo(MatchRecord record, DateTime now, TimeSpan within)
    {
        var touched = record.UpdatedUtc;
        if (record.CurrentLog is { } log && File.Exists(log) && File.GetLastWriteTimeUtc(log) > touched)
            touched = File.GetLastWriteTimeUtc(log);
        return now - touched > within;
    }

    /// <summary>Whether a match is saved to be resumed.</summary>
    public bool Has(string id) => id.All(char.IsAsciiLetterOrDigit) && File.Exists(PathOf(id));

    /// <summary>The matches their players saved for later, the last saved first.</summary>
    public IReadOnlyList<MatchRecord> Kept() => All().Where(x => x.Kept).OrderByDescending(x => x.UpdatedUtc).ToList();

    /// <summary>
    /// Forgets a saved match. Tried again while something briefly holds the file, as in <see cref="Save"/>; a file that can't be deleted then is
    /// left, since this is called from the match's own thread, where throwing would end the server.
    /// </summary>
    public void Delete(string id)
    {
        lock (_saving.GetOrAdd(id, _ => new object()))
            for (var attempt = 1; attempt <= 5; attempt++)
            {
                try
                {
                    File.Delete(PathOf(id));
                    return;
                }
                catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
                {
                    Thread.Sleep(50 * attempt);
                }
            }
    }

    /// <summary>The records saved; one that can't be read is skipped (and left for a look), though not for something else having it open for a moment.</summary>
    public IEnumerable<MatchRecord> All()
    {
        if (!Directory.Exists(folder))
            yield break;
        foreach (var path in Directory.GetFiles(folder, "*.json"))
        {
            if (Read(path) is { Id: not null } record)
                yield return record;
        }
    }

    static MatchRecord Read(string path)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return JsonSerializer.Deserialize<MatchRecord>(File.ReadAllText(path), Json);
            }
            catch (Exception ex) when (ex is JsonException or FileNotFoundException || attempt == 5 && ex is IOException or UnauthorizedAccessException)
            {
                return null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(50 * attempt);
            }
        }
    }

    string PathOf(string id) => Path.Combine(folder, $"{id}.json");

    /// <summary>
    /// The answers a saved game's log holds, in order, with the prompts they answered, and when the game began (its
    /// log's name). A cut-off last line (the server stopped mid-write) is left out.
    /// </summary>
    public static (GameHeader Header, IReadOnlyList<ResumedAnswer> Answers) ReadLog(string path)
    {
        GameHeader header = null;
        var answers = new List<ResumedAnswer>();
        var lines = File.ReadAllLines(path).Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
        for (var i = 0; i < lines.Count; i++)
        {
            System.Text.Json.Nodes.JsonObject node;
            try
            {
                node = System.Text.Json.Nodes.JsonNode.Parse(lines[i])!.AsObject();
            }
            catch (JsonException) when (i == lines.Count - 1 && header is not null)
            {
                break;
            }
            switch ((string)node["type"])
            {
                case "game":
                    header = node.Deserialize<GameHeader>(EventJson.Options);
                    break;
                case "decision":
                    answers.Add(new ResumedAnswer((int)node["seat"], node["response"].Deserialize<RecordedResponse>(EventJson.Options).ToResponse(), (bool)node["auto"],
                        node["prompt"]?.Deserialize<PromptView>(EventJson.Options)));
                    break;
            }
        }
        return (header ?? throw new InvalidDataException($"{path} has no game header"), answers);
    }
}
