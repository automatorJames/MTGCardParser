using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using MTGDuel.Server.Logs;
using MTGDuel.Server.Play;
using MTGDuel.Server.Views;

namespace MTGDuel.Server.Playtest;

/// <summary>The playtest protocol's version and the roles its clients take (tools/playtest/PROTOCOL.md).</summary>
public static class PlaytestProtocol
{
    /// <summary>Raised when a tool's arguments or output change shape; clients may check it with the protocol tool.</summary>
    public const string Version = "2.0";

    public const string RoleHeader = "X-Duel-Role";

    /// <summary>The playing agent: plays and notes suspicions; the auditor: reads the finished game and files reports.</summary>
    public const string Play = "play", Audit = "audit";

    /// <summary>The tools each role is shown (a client with no role sees them all: the duel screen's assistant).</summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlySet<string>> Tools = new Dictionary<string, IReadOnlySet<string>>
    {
        [Play] = new HashSet<string> { "next_decision", "decide", "board", "note", "card", "log", "protocol" },
        [Audit] = new HashSet<string> { "audit_bundle", "notes", "invariants", "card", "log", "events", "bot_decisions", "decisions", "reports", "file_report", "protocol" },
    };
}

/// <summary>A suspicion the playtester noted while playing, for the auditor: the log index it's about and a line.</summary>
public sealed record PlaytestNote(int Game, int Turn, int LogIndex, string Text, DateTime AtUtc);

/// <summary>The agent playing or auditing a seat, as the runner names it: its adapter (claude-code, codex, deepseek, …), model and effort.</summary>
public sealed record PlaytestAgent(string Platform, string Model = null, string Effort = null);

/// <summary>
/// A playtested seat's settings, kept in the match's playtest folder (session-seatN.json) so a server restart resumes the
/// seat as it was set up: lean stops stayed lean, the agents' names stay on their reports.
/// </summary>
public sealed record PlaytestSettings(string Auto = "trivial", bool AutoFileInvariants = false, int StretchTurns = 0, string Stops = "full",
    PlaytestAgent Player = null, PlaytestAgent Auditor = null, string Run = null);

/// <summary>Calls of one tool by one role, and the characters they returned (what a model reads: a proxy for its tokens).</summary>
public sealed class ToolStats
{
    public int Calls;
    public long Chars;
}

/// <summary>
/// One playtested seat's state on the server, across MCP sessions and CLI calls: what the playtester last saw (so the next
/// decision is told as what changed), the decisions answered for it, its notes, the invariant findings, and tool use.
/// Notes and findings are kept in the match's playtest folder too, so they outlive the server.
/// </summary>
public sealed class PlaytestSession
{
    readonly object _gate = new();
    readonly List<PlaytestNote> _notes = [];
    readonly List<string> _autoSince = [];
    SeatView _lastView;
    int _lastLines, _lastGame;
    (int Game, long Size, string Text) _bundle;

    public PlaytestSession(string matchId, int seat, string folder)
    {
        (MatchId, Seat, Folder) = (matchId, seat, folder);
        if (File.Exists(SettingsPath))
            try
            {
                Settings = JsonSerializer.Deserialize<PlaytestSettings>(File.ReadAllText(SettingsPath), EventJson.Options) ?? Settings;
            }
            catch (Exception ex) when (ex is JsonException or IOException)
            {
            }
        var path = NotesPath;
        if (File.Exists(path))
            foreach (var line in File.ReadAllLines(path).Where(x => x.Length > 0))
                try
                {
                    _notes.Add(JsonSerializer.Deserialize<PlaytestNote>(line, EventJson.Options));
                }
                catch (JsonException)
                {
                }
    }

    public string MatchId { get; }
    public int Seat { get; }

    /// <summary>The match's playtest folder: notes.jsonl, invariants.jsonl (and the runner's own files).</summary>
    public string Folder { get; }

    string NotesPath => Path.Combine(Folder, $"notes-seat{Seat}.jsonl");

    string SettingsPath => Path.Combine(Folder, $"session-seat{Seat}.json");

    /// <summary>The seat's settings as last saved (<see cref="Save"/>), read back when the session is made again after a restart.</summary>
    public PlaytestSettings Settings { get; private set; } = new();

    /// <summary>Changes the seat's settings and keeps them in the match's folder.</summary>
    public void Save(Func<PlaytestSettings, PlaytestSettings> change)
    {
        lock (_gate)
        {
            Settings = change(Settings);
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(SettingsPath, JsonSerializer.Serialize(Settings, EventJson.Options), new UTF8Encoding(false));
            }
            catch (IOException)
            {
            }
        }
    }

    public AutoAnswerMode Auto
    {
        get => Settings.Auto == "off" ? AutoAnswerMode.Off : AutoAnswerMode.Trivial;
        set => Save(x => x with { Auto = value == AutoAnswerMode.Off ? "off" : "trivial" });
    }

    /// <summary>Whether the invariant checks' high-confidence findings are filed as reports as they're found (source "invariant").</summary>
    public bool AutoFileInvariants
    {
        get => Settings.AutoFileInvariants;
        set => Save(x => x with { AutoFileInvariants = value });
    }

    /// <summary>The agent of a role (play or audit), if the runner named it.</summary>
    public PlaytestAgent AgentOf(string role) => role == PlaytestProtocol.Audit ? Settings.Auditor : role == PlaytestProtocol.Play ? Settings.Player : null;

    /// <summary>
    /// Turns of play per stretch (0: the whole game in one): when a stretch is done the playtester is told to stop, and the
    /// next call starts the next stretch with the whole board, so a fresh agent context can take it up (the runner starts
    /// one per stretch; an agent's context, and what each call costs, stays small).
    /// </summary>
    public int StretchTurns
    {
        get => Settings.StretchTurns;
        set => Save(x => x with { StretchTurns = value });
    }

    int _stretchFrom = -1;

    /// <summary>Whether the stretch is done at this turn: true once, then the next stretch begins at the next call.</summary>
    public bool StretchDone(int turn)
    {
        lock (_gate)
        {
            if (StretchTurns <= 0)
                return false;
            if (_stretchFrom < 0)
                _stretchFrom = turn;
            if (turn < _stretchFrom + StretchTurns)
                return false;
            // The next stretch's first decision shows the whole board, to a context that hasn't seen it.
            (_stretchFrom, _lastView) = (-1, null);
            return true;
        }
    }

    public int AutoAnswered { get; private set; }
    public int DecisionsShown { get; private set; }

    public ConcurrentDictionary<string, ToolStats> Stats { get; } = new();

    public void Count(string role, string tool, int chars)
    {
        var stats = Stats.GetOrAdd($"{role ?? "-"}/{tool}", _ => new ToolStats());
        Interlocked.Increment(ref stats.Calls);
        Interlocked.Add(ref stats.Chars, chars);
    }

    /// <summary>A decision answered by the server (AutoAnswer), to be mentioned in the next delta.</summary>
    public void Answered(string why)
    {
        lock (_gate)
        {
            _autoSince.Add(why);
            AutoAnswered++;
        }
    }

    /// <summary>
    /// The decision as the playtester reads it: the whole board the first time in a game (or when asked), otherwise what
    /// changed since the decision it saw last; then the decision.
    /// </summary>
    public string Render(SeatView view, PromptView prompt, IReadOnlyList<LogLine> lines, int game, bool full)
    {
        lock (_gate)
        {
            var fresh = _lastView is null || _lastGame != game || lines.Count < _lastLines;
            var text = new StringBuilder();
            if (fresh || full)
            {
                if (fresh && lines.Count > 0)
                    foreach (var line in lines.TakeLast(15))
                        text.AppendLine($"#{line.Index} {line.Text}");
                text.Append(CompactText.Board(view));
                if (!fresh && _autoSince.Count > 0)
                    text.AppendLine($"auto-answered for you: {string.Join("; ", _autoSince)}");
            }
            else
                text.Append(CompactText.Delta(_lastView, view, lines.Skip(_lastLines).ToList(), _autoSince));
            _autoSince.Clear();
            (_lastView, _lastLines, _lastGame) = (view, lines.Count, game);
            DecisionsShown++;
            return text + CompactText.Decision(view, prompt);
        }
    }

    /// <summary>
    /// The log lines since the decision the playtester saw last, for the end of a game: playtesters lost on the opponent's
    /// turn, the damage auto-passed through, and read "GAME OVER" with no cause in sight ("nothing visible should have killed me").
    /// </summary>
    public string Final(IReadOnlyList<LogLine> lines, int game)
    {
        lock (_gate)
        {
            var unseen = _lastGame == game && lines.Count >= _lastLines ? lines.Skip(_lastLines).ToList() : lines.TakeLast(15).ToList();
            _lastLines = lines.Count;
            var text = new StringBuilder();
            foreach (var line in unseen.TakeLast(30))
                text.AppendLine($"#{line.Index} {line.Text}");
            return text.ToString();
        }
    }

    public PlaytestNote Note(int game, int turn, int logIndex, string text)
    {
        var note = new PlaytestNote(game, turn, logIndex, text.Trim(), DateTime.UtcNow);
        lock (_gate)
        {
            _notes.Add(note);
            Directory.CreateDirectory(Folder);
            File.AppendAllText(NotesPath, JsonSerializer.Serialize(note, EventJson.Options) + "\n", new UTF8Encoding(false));
        }
        return note;
    }

    public IReadOnlyList<PlaytestNote> Notes
    {
        get
        {
            lock (_gate)
                return _notes.ToList();
        }
    }

    /// <summary>The audit bundle of a game, built once per game and log length (building it replays the game).</summary>
    public string Bundle(int game, string log, Func<string> build)
    {
        var size = File.Exists(log) ? new FileInfo(log).Length : 0;
        lock (_gate)
        {
            if (_bundle.Text is null || _bundle.Game != game || _bundle.Size != size)
                _bundle = (game, size, build());
            return _bundle.Text;
        }
    }
}

/// <summary>The playtest sessions, one per playtested seat, and each playtested match's invariant monitor.</summary>
public sealed class PlaytestSessions(DuelSettings settings)
{
    readonly ConcurrentDictionary<(string, int), PlaytestSession> _sessions = new();

    public string FolderOf(string matchId) => Path.Combine(settings.PlaytestsFolder, matchId);

    public PlaytestSession For(string matchId, int seat) => _sessions.GetOrAdd((matchId, seat), key => new PlaytestSession(key.Item1, key.Item2, FolderOf(key.Item1)));

    public PlaytestSession Existing(string matchId, int seat) => _sessions.TryGetValue((matchId, seat), out var session) ? session : null;

    /// <summary>
    /// Starts the invariant checks on a playtested match (once): each finding is kept in the match's invariants.jsonl, and
    /// a high-confidence one is filed as a report when the seat's session says so.
    /// </summary>
    public void Watch(Match match, int seat)
    {
        if (match.Invariants is not null)
            return;
        var folder = FolderOf(match.Id);
        var monitor = new InvariantMonitor();
        monitor.Found = finding =>
        {
            try
            {
                Directory.CreateDirectory(folder);
                File.AppendAllText(Path.Combine(folder, "invariants.jsonl"), JsonSerializer.Serialize(finding, EventJson.Options) + "\n", new UTF8Encoding(false));
                if (finding.Confidence == Invariants.High && Existing(match.Id, seat) is { AutoFileInvariants: true })
                    match.ReportBug(seat, new BugReportInput($"Invariant {finding.Check}: {string.Join(", ", finding.Cards.DefaultIfEmpty("game state"))}",
                        $"{finding.Text}\nFound by the server's invariant checks (no AI) at event #{finding.LogIndex}, turn {finding.Turn} {finding.Step}.", BugReportKinds.Engine, null), Source);
            }
            catch (Exception ex) when (ex is IOException or ArgumentException or InvalidOperationException)
            {
            }
        };
        match.Invariants = monitor;
    }

    public const string Source = "invariant";

    /// <summary>
    /// A playtested seat's stops. A playtester answers its own spells too (Psychatog pumped in response to its own Sickening
    /// Dreams), so "full" asks after them; "lean" stops on the opponent's turn only when it puts something on the stack, and
    /// not after the playtester's own spells.
    /// </summary>
    public static StopSettings StopsFor(StopSettings current, string stops) => stops == "lean"
        ? current with { TheirTurn = [], AutoPassOwnSpells = true }
        : current with { AutoPassOwnSpells = false };

    public void Forget(string matchId)
    {
        foreach (var key in _sessions.Keys.Where(x => x.Item1 == matchId).ToList())
            _sessions.TryRemove(key, out _);
    }
}
