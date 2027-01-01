using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Play;
using MTGDuel.Server.Views;
using MTGEngine.Core;

namespace MTGDuel.Server.Logs;

/// <summary>A player as the log's header records them: <see cref="Cards"/> is the deck in the order it went to <see cref="Game.Start"/>, which the shuffle starts from.</summary>
/// <param name="Sideboard">The cards outside the game (a wish fetches from them); null in logs from before they were.</param>
public sealed record PlayerHeader(int Player, int Seat, string Name, string Kind, string Bot, string DeckId, IReadOnlyList<string> Cards, IReadOnlyList<string> Sideboard = null);

/// <summary>Everything needed to play the game again: engine version, rules, seed, settings, and each player's deck.</summary>
public sealed record GameHeader(int Version, string MatchId, int GameNumber, int Seed, string EngineCommit, string RulesPath, DateTime StartedUtc, int StartingLife, int HandSize, bool Mulligans, int MaxTurns, IReadOnlyList<PlayerHeader> Players,
    // Players who were offered tapping for mana by hand (Game.TapsForManaByHand): their action lists are longer, so a replay needs the same.
    IReadOnlyList<int> TapsForManaByHand = null,
    // What each player started at, in the order of Players, where they didn't all start at StartingLife.
    IReadOnlyList<int> Lives = null,
    // What each player began with beyond the usual, in the same order (null for one who had nothing), and the rules of the house.
    IReadOnlyList<SeatAhead> Ahead = null, IReadOnlyList<string> House = null,
    // The fewest cards each deck could have (Deck.MinimumCards), in the same order, where that isn't sixty of both.
    IReadOnlyList<int> Fewest = null)
{
    public IReadOnlyList<HeadStart> HeadStarts(DeckCatalog catalog) => Ahead?.Select(x => x?.Start(catalog)).ToList();
}

/// <summary>An engine response exactly as given, so a replay can give it again.</summary>
public sealed record RecordedResponse(int Index = 0, IReadOnlyList<TargetView> Targets = null, IReadOnlyList<int> Objects = null, IReadOnlyList<BlockOption> Blocks = null, bool Yes = false, int Number = 0, bool Cancel = false, string Text = null,
    IReadOnlyList<RecordedAttack> Attacks = null, IReadOnlyList<int> Amounts = null)
{
    public static RecordedResponse From(DecisionResponse r) => new(
        r.Index,
        r.Targets?.Select(ViewProjector.Target).ToList(),
        r.Objects?.Select(x => x.Value).ToList(),
        r.Blocks?.Select(x => new BlockOption(x.Blocker.Value, x.Attacker.Value)).ToList(),
        r.Yes,
        r.Number,
        r.Cancel,
        r.Text,
        // Each attacker with what it attacks: without them a replay sent attacks at a planeswalker at its controller.
        r.Attacks?.Select(x => new RecordedAttack(x.Attacker.Value, ViewProjector.Target(x.Defender))).ToList(),
        r.Amounts);

    public DecisionResponse ToResponse() => new(
        Index,
        Targets?.Select(x => new TargetRef(x.Object is { } o ? new ObjectId(o) : null, x.Player is { } p ? new PlayerId(p) : null, x.Ability)).ToImmutableList(),
        Objects?.Select(x => new ObjectId(x)).ToImmutableList(),
        Blocks?.Select(x => (new ObjectId(x.Blocker), new ObjectId(x.Attacker))).ToImmutableList(),
        Yes,
        Number,
        Attacks: Attacks?.Select(x => (new ObjectId(x.Attacker), Ref(x.Defender))).ToImmutableList(),
        Cancel: Cancel,
        Text: Text,
        Amounts: Amounts?.ToImmutableList());

    /// <summary>
    /// A division of damage from a game played when it was asked as one number for each creature but the last (each out of what was
    /// left, until none was): <paramref name="next"/> gives those answers in turn.
    /// </summary>
    public static DecisionResponse FromNumbers(DivideDamage divide, Func<int> next)
    {
        var (amounts, left) = (new int[divide.Among.Count], divide.Total);
        for (var i = 0; i < amounts.Length && left > 0; i++)
            left -= amounts[i] = i == amounts.Length - 1 ? left : Math.Clamp(next(), 0, left);
        return new DecisionResponse(Amounts: [.. amounts]);
    }

    static TargetRef Ref(TargetView x) => new(x.Object is { } o ? new ObjectId(o) : null, x.Player is { } p ? new PlayerId(p) : null, x.Ability);
}

/// <summary>An attacker and what it attacks (a player, planeswalker or battle), as a response declared them.</summary>
public sealed record RecordedAttack(int Attacker, TargetView Defender);

/// <summary>
/// One game's log, a JSON object a line: "game" (the <see cref="GameHeader"/>), then as the game goes "events" (the
/// events since the last line) and "decision" (who was asked what, what they could see, what they answered and how
/// long it took), and last "end". The engine is deterministic given the header and the answers, so the decisions
/// alone replay the game; the rest is for reading and training without the engine.
/// </summary>
public sealed class GameLogWriter : IDisposable
{
    static readonly JsonSerializerOptions Json = EventJson.Options;
    readonly StreamWriter _writer;
    int _eventsWritten;
    int _decisions;

    public string Path { get; }

    /// <summary>How many decisions the log holds: a bug report's position.</summary>
    public int Decisions => _decisions;

    public GameLogWriter(string folder, GameHeader header)
    {
        Directory.CreateDirectory(folder);
        Path = System.IO.Path.Combine(folder, $"{header.StartedUtc:yyyyMMdd-HHmmss}-{header.MatchId}-g{header.GameNumber}.jsonl");
        WhenFree(Path);
        _writer = new StreamWriter(Path, append: false, new UTF8Encoding(false)) { AutoFlush = false };
        Write("game", JsonSerializer.SerializeToNode(header, Json));
    }

    /// <summary>
    /// Waits until nobody is writing a log any more. A match put by lets go of its log only once its game's thread has
    /// stopped, and its player may be back sooner than that.
    /// </summary>
    public static void WhenFree(string path)
    {
        for (var tries = 0; tries < 200 && File.Exists(path); tries++)
        {
            try
            {
                // Whoever writes a log lets others only read it meanwhile.
                using var _ = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
                return;
            }
            catch (IOException)
            {
                Thread.Sleep(50);
            }
        }
    }

    /// <summary>The events the game has logged since the last call.</summary>
    public void Events(IReadOnlyList<GameEvent> log)
    {
        if (log.Count <= _eventsWritten)
            return;
        var events = new JsonArray();
        for (var i = _eventsWritten; i < log.Count; i++)
            events.Add(EventJson.Event(log[i]));
        Write("events", new JsonObject { ["from"] = _eventsWritten, ["events"] = events });
        _eventsWritten = log.Count;
    }

    /// <summary>
    /// A decision and its answer; <paramref name="observation"/> is what the deciding player could see (left out for
    /// answers given automatically), <paramref name="state"/> the whole game, nothing hidden (playtesting only).
    /// </summary>
    public void Decision(int player, int seat, PromptView prompt, DecisionResponse response, long ms, bool automatic, SeatView observation, SeatView state = null)
    {
        var line = new JsonObject
        {
            ["n"] = _decisions++,
            ["player"] = player,
            ["seat"] = seat,
            ["kind"] = prompt.Kind,
            ["auto"] = automatic,
            ["ms"] = ms,
            ["prompt"] = JsonSerializer.SerializeToNode(prompt, Json),
            ["response"] = JsonSerializer.SerializeToNode(RecordedResponse.From(response), Json),
        };
        if (observation is not null)
            line["observation"] = JsonSerializer.SerializeToNode(observation, Json);
        if (state is not null)
            line["state"] = JsonSerializer.SerializeToNode(state, Json);
        Write("decision", line);
    }

    public void End(int? winnerPlayer, int? winnerSeat, string reason, int turns)
    {
        Write("end", new JsonObject { ["winner"] = winnerPlayer, ["winnerSeat"] = winnerSeat, ["reason"] = reason, ["turns"] = turns, ["endedUtc"] = DateTime.UtcNow });
        _writer.Flush();
    }

    void Write(string type, JsonNode body)
    {
        var line = body as JsonObject ?? new JsonObject { ["value"] = body };
        var typed = new JsonObject { ["type"] = type };
        foreach (var (key, value) in line.ToList())
        {
            line.Remove(key);
            typed[key] = value;
        }
        _writer.WriteLine(typed.ToJsonString(Json));
        // Flushed at each decision a human makes (through Flush) and at the end; a crash loses at most a turn of bot play.
    }

    // A finished game's log is closed and complete: a bug report filed after the game (Match.ReportBug) flushes nothing.
    bool _closed;

    public void Flush()
    {
        if (!_closed)
            _writer.Flush();
    }

    public void Dispose()
    {
        _closed = true;
        _writer.Dispose();
    }
}
