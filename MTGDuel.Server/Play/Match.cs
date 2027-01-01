using System.Diagnostics;
using System.Text.Json.Nodes;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Logs;
using MTGDuel.Server.Views;
using MTGEngine.Core;

namespace MTGDuel.Server.Play;

/// <summary>Where a match's updates go: the hub sends them to the seat's connections; tests collect them.</summary>
public interface IMatchSink
{
    void View(Match match, int seat, SeatView view);
    void Prompt(Match match, int seat, PromptView prompt);
    void Log(Match match, int seat, IReadOnlyList<LogLine> lines);
    void Status(Match match, MatchStatus status);
}

/// <summary>A moment of a game a report is bound to: the log line it cites, its turn and step, and the events and decisions the log had then.</summary>
public sealed record ReportPosition(int LogIndex, int Turn, string Step, int Events, int Decisions);

/// <summary>Where the game in progress stands, for the playtest dashboard (never logged): its turn and step, whose turn it is, when the turn, step or active player last changed and when the last decision was asked for.</summary>
public sealed record MatchProgress(int Game, int Turn, string Step, int ActiveSeat, string ActiveName, DateTime ChangedUtc, DateTime LastDecisionUtc);

/// <summary>How a game of the match ended.</summary>
public sealed record GameResult(int GameNumber, int? WinnerSeat, string Reason, int Turns, string LogPath);

public sealed record SeatStatus(int Index, string Name, bool Human, string Bot, string DeckId, string Archetype, IReadOnlyList<DeckEntry> Main, IReadOnlyList<DeckEntry> Sideboard, bool Submitted)
{
    /// <summary>The cards of this seat's deck, lands apart, that the other has seen so far in the match, each once: for whoever sideboards against it. Null before there is a second game to prepare for.</summary>
    public IReadOnlyList<string> Seen { get; init; }
}

/// <summary>The match as everyone sees it between and around games. <see cref="Phase"/>: starting, playing, sideboarding, over, error.</summary>
public sealed record MatchStatus(string Id, string Phase, int GameNumber, int BestOf, IReadOnlyList<int> Score, IReadOnlyList<SeatStatus> Seats, IReadOnlyList<GameResult> Games, string Error, bool Debug = false)
{
    /// <summary>Whether anyone is at the match now (a connection that joined it, or an agent playing it): in the list of matches only.</summary>
    public bool Here { get; init; }

    /// <summary>What the larger game lets its player do at the table (<see cref="MatchSetup.PartOf"/>); null for a duel on its own.</summary>
    public TableAids Aids { get; init; }
}

/// <summary>What is offered at the table of a duel in a larger game. <see cref="Autoplay"/>: a bot is sitting in for the player just now.</summary>
/// <param name="Pause">How long (ms) the screen holds after each move while it does, as the player last set it; null: as usual.</param>
public sealed record TableAids(bool Autoplay, int? Pause = null);

/// <summary>A seat as the setup screen asks for it: a human, or a bot of some kind; and a net deck, a saved deck ("my/&lt;id&gt;") or a pasted list.</summary>
/// <param name="Life">What this seat starts at, where it isn't the match's starting life.</param>
/// <param name="Ahead">What this seat begins each game with beyond the usual.</param>
public sealed record SeatSetup(string Name, bool Human, Bots.BotSpec Bot, string DeckId, string DeckText = null, int? Life = null, SeatAhead Ahead = null);

/// <summary><see cref="Debug"/>: playtesting — the log keeps the whole game state at each human decision, and the screen offers bug reports.</summary>
/// <summary>A decision a bot made: the decision's number in the game's log, the prompt, the answer in words, and the plans a searching bot weighed (best first).</summary>
public sealed record BotDecision(int Game, int Decision, int Turn, string Step, int Seat, string Kind, string Prompt, string Chosen, long Ms, IReadOnlyList<PlanScore> Plans);

// PlaytestSeats: the seats played by an external playtester, kept with the match so a resumed one is still played fairly
// (after a restart its tools showed the whole game, the bot's hand and library by name).
public sealed record MatchSetup(IReadOnlyList<SeatSetup> Seats, int BestOf = 1, int? ClockMinutes = null, int? Seed = null, bool Mulligans = true, int StartingLife = 20, bool Debug = false,
    // House: rules of the house, by the names of the cards that say them (SeatAhead.House).
    // Among: the format whose decks a bot takes its opponent to be playing one of, if neither deck says.
    // PartOf: the larger game this duel is part of, by a word its bug reports are marked with ("overworld"). Its player may take one
    // step back, have a bot play on for them, and report bugs, all without a debug match's sight of hidden cards.
    IReadOnlyList<int> PlaytestSeats = null, IReadOnlyList<string> House = null, string Among = null, string PartOf = null,
    // Fewest: the fewest cards a deck may have where this is played (Yorion asks); null: as the decks' formats have it.
    int? Fewest = null);

/// <summary>
/// A match of one or three games between two seats. Runs on a thread of its own (the engine is synchronous: a human
/// seat blocks it while waiting for an answer). Before every decision the game is published to the human seats -
/// their views, the new log lines - and every decision is written to the game's log.
/// </summary>
public sealed class Match
{
    readonly DeckCatalog _catalog;
    readonly DuelSettings _settings;
    readonly IMatchSink _sink;
    MatchSetup _setup;

    /// <summary>What the match was set up as.</summary>
    public MatchSetup Setup => _setup;

    /// <summary>Whether an external playtester plays this seat (kept across a restart).</summary>
    public bool Playtested(int seat) => _setup.PlaytestSeats?.Contains(seat) == true;

    /// <summary>The seats an external playtester plays.</summary>
    public IReadOnlyList<int> PlaytestSeats => _setup.PlaytestSeats ?? [];

    /// <summary>Notes a seat as played, or no longer played, by an external playtester; saved with the match as it goes.</summary>
    public void MarkPlaytested(int seat, bool on)
    {
        _setup = _setup with { PlaytestSeats = on ? [.. PlaytestSeats.Where(x => x != seat), seat] : PlaytestSeats.Where(x => x != seat).ToList() };
        Save(_writer?.Path);
    }
    readonly Seat[] _seats;
    readonly DeckList[] _decks;
    readonly Dictionary<string, string>[] _printings;
    readonly List<DeckEntry>[] _main;
    readonly List<DeckEntry>[] _side;
    readonly bool[] _submitted;
    // By seat, the names of its nonland cards the other seat has seen (under _lines).
    readonly SortedSet<string>[] _seen = [new(StringComparer.Ordinal), new(StringComparer.Ordinal)];
    // By seat, its nonland cards by the engine's names for them.
    readonly Dictionary<string, string>[] _telling;
    readonly int[] _score = new int[2];
    readonly List<GameResult> _games = [];
    readonly ManualResetEventSlim _sideboarded = new(false);
    readonly string _engineCommit;
    Thread _thread;
    string _phase = "starting";
    string _error;
    int _gameNumber;

    // The game being played.
    Game _game;
    int[] _seatOfPlayer = [0, 1];
    GameLogWriter _writer;
    // The writer is used on the game's thread, and by a bug report from the hub's.
    readonly Lock _writerLock = new();
    GameHeader _header;
    int _published;
    long _logSeq;
    readonly Dictionary<ObjectId, List<string>> _skipped = new();
    readonly Dictionary<int, ObjectId> _stackSources = new();
    int? _resolving;
    readonly Dictionary<int, List<LogLine>> _lines = new();
    readonly Dictionary<int, SeatView> _views = new();
    // Every answer given in the game being played, in order, so it can be replayed up to a point (Ctrl+Z in a debug
    // match); and while replaying, the answers still to give.
    readonly List<Answered> _answered = [];

    /// <summary>An answer given in the game. <see cref="Mana"/>: 1 for a land tapped by hand, -1 for one untapped again.</summary>
    readonly record struct Answered(int Seat, DecisionResponse Response, bool Automatic, bool Action, int Mana = 0);

    /// <summary>In a larger game's duel: how many answers there were before the last undo. None of those is taken back any more, so that there is only ever one step.</summary>
    int _settled;

    bool Aided => _setup.PartOf is not null;
    readonly Queue<Answered> _replay = new();
    // Debug: what each undo took back, latest last, for redo; emptied when the player answers anything anew.
    readonly Stack<List<Answered>> _redo = new();
    volatile bool _redoing;
    readonly IReadOnlyList<Deck> _botDeckModel;
    // Resuming after a restart: the record it was saved as, and while the game in progress is replayed, its answers
    // still to give (checked against what the engine asks now: a change to the engine may part the two).
    readonly MatchStore _store;
    readonly MatchRecord _resume;
    readonly Queue<ResumedAnswer> _resumed = new();
    int _resumedGiven;
    int _resumedTotal;
    // Every answer given again: said in the log at the next decision, once the last one has taken effect.
    bool _resumedAll;

    public string Id { get; }
    public IReadOnlyList<Seat> Seats => _seats;

    /// <param name="store">Where the match is saved as it goes, to be resumed after a restart (none: it isn't).</param>
    /// <param name="resume">The record of a match being resumed: its id, seed, decks and games so far.</param>
    public Match(MatchSetup setup, DeckCatalog catalog, DuelSettings settings, IMatchSink sink, string engineCommit, UserDecks userDecks = null, MatchStore store = null, MatchRecord resume = null)
    {
        if (setup.Seats.Count != 2)
            throw new ArgumentException("A duel has two seats.");
        Id = resume?.Id ?? Guid.NewGuid().ToString("N")[..10];
        (_store, _resume) = (store, resume);
        (_setup, _catalog, _settings, _sink, _engineCommit) = (setup, catalog, settings, sink, engineCommit);
        _decks = setup.Seats.Select((s, i) => s.DeckText is { Length: > 0 } text
                ? catalog.Parse(text, $"pasted/{Id}/{i}")
                : s.DeckId?.StartsWith(UserDecks.Prefix, StringComparison.Ordinal) == true
                    ? userDecks?.AsDeckList(s.DeckId[UserDecks.Prefix.Length..], catalog) ?? throw new ArgumentException($"No saved deck {s.DeckId[UserDecks.Prefix.Length..]}")
                : s.DeckId?.StartsWith(DeckLibrary.Prefix, StringComparison.Ordinal) == true
                    ? userDecks?.Library?.AsDeckList(s.DeckId, catalog) ?? throw new ArgumentException($"No library deck {s.DeckId}")
                    : catalog.NetDecks.FirstOrDefault(x => x.Id == s.DeckId) ?? throw new ArgumentException($"No deck {s.DeckId}"))
            .ToArray();
        // A debug match plays any deck: no copy limits or minimum size, and cards the engine can't run left out (it
        // has no rules for them). Otherwise a deck must be playable as it stands.
        if (setup.Debug)
            _decks = _decks.Select(x => x with { Main = Runnable(x.Main), Sideboard = Runnable(x.Sideboard), Missing = [], MinimumCards = 0 }).ToArray();
        foreach (var deck in _decks)
            if (!deck.Playable)
                throw new ArgumentException($"{deck.Archetype} can't be played: {(deck.MainCount < deck.MinimumCards ? $"{deck.MainCount} cards" : string.Join(", ", deck.Missing.Select(x => x.Contains("copies") ? x : $"the engine can't run {x}")))}");
        // A card nobody knows is found out now, and not as the game begins.
        foreach (var seat in setup.Seats)
            seat.Ahead?.Start(catalog);
        SeatAhead.House(catalog, setup.House);
        _main = resume?.Main is { Count: 2 } main ? main.Select(x => x.ToList()).ToArray() : _decks.Select(x => x.Main.ToList()).ToArray();
        // The art each deck chose, by card: shown on its cards wherever they go.
        _printings = _decks.Select(x => x.Main.Concat(x.Sideboard).Where(e => e.Printing is not null).GroupBy(e => e.Name)
            .ToDictionary(g => g.Key, g => g.First().Printing, StringComparer.OrdinalIgnoreCase)).ToArray();
        _side = resume?.Side is { Count: 2 } side ? side.Select(x => x.ToList()).ToArray() : _decks.Select(x => x.Sideboard.ToList()).ToArray();
        _submitted = new bool[2];
        _telling = _decks.Select(x => x.Main.Concat(x.Sideboard).Select(e => (e.Name, Card: catalog.Definition(e.Name))).Where(e => e.Card is not null && !e.Card.Types.Contains("Land"))
            .DistinctBy(e => e.Card.Name).ToDictionary(e => e.Card.Name, e => e.Name)).ToArray();
        for (var i = 0; i < 2; i++)
            _seen[i].UnionWith(resume?.Seen?.ElementAtOrDefault(i) ?? []);
        // A searching bot guesses its opponent's deck from the format's playable lists (it isn't told the list).
        var format = _decks.FirstOrDefault(x => x.Format is not ("pasted" or "my"))?.Format ?? setup.Among;
        // With two decks of the player's own neither says, so the bot goes by its own cards: without lists it would deal its opponent's hand
        // from the very deck the opponent plays.
        _botDeckModel = Bots.BotFactory.LikelyDecks(catalog, format, setup.Seats.ToList().FindIndex(x => !x.Human) is var bot and >= 0 ? _decks[bot].Main.SelectMany(x => Enumerable.Repeat(x.Name, x.Count)) : []);

        var seed = setup.Seed ?? Random.Shared.Next();
        _seats = setup.Seats.Select((s, i) => s.Human
            ? (Seat)new HumanSeat(i, s.Name)
            : new BotSeat(i, s.Name, () => Bots.BotFactory.Create(s.Bot, seed + 7919 * (i + 1) + _gameNumber, _botDeckModel), s.Bot.ToString(),
                // (Its close choices only while a person at the other seat thinks: against another bot there is no such time.)
                setup.Seats[1 - i].Human && Bots.BotFactory.OnlyWhileIdle(s.Bot) ? () => Bots.BotFactory.Create(new("search", new Dictionary<string, string> { ["closedeals"] = "0" }), seed + _gameNumber, _botDeckModel) : null))
            .ToArray();
        foreach (var seat in _seats)
            seat.Match = this;
        Seed = seed;
    }

    public int Seed { get; }

    /// <summary>The turn of the game being played (read from another thread: a reference read of the immutable state).</summary>
    public int CurrentTurn => _game?.State.Turn ?? 0;

    volatile MatchProgress _progress;

    /// <summary>Where the game stands as of its last decision (null before the first); read from other threads.</summary>
    public MatchProgress Progress => _progress;

    /// <summary>When the game in progress (or the last one) started; null before the first.</summary>
    public DateTime? GameStartedUtc { get; private set; }

    /// <summary>Whether this match was taken up again after a restart.</summary>
    public bool Resumed => _resume is not null;

    /// <summary>The log of the game in progress written out now (the server is stopping): it's what a resume replays.</summary>
    public void FlushLog()
    {
        lock (_writerLock)
            _writer?.Flush();
    }

    volatile bool _kept;

    /// <summary>Closed to be gone on with later (<see cref="SaveForLater"/>), and so not over, whatever its status says.</summary>
    public bool Kept => _kept;

    /// <summary>When the match last asked a decision: an agent's match is over once it's long ago.</summary>
    public DateTime ActiveUtc { get; private set; } = DateTime.UtcNow;

    /// <summary>
    /// "Save and leave": the match as it stands kept until its player takes it up again, and closed here. False when it's over, or
    /// nowhere to keep it.
    /// </summary>
    public bool SaveForLater()
    {
        if (_store is null || _phase is "over" or "error")
            return false;
        // (Between games there's no log to take up: the next game starts from its sideboarding.)
        var log = _phase == "playing" ? FlushedLog() : null;
        _store.Save(new MatchRecord(Id, _setup with { Seed = Seed }, _main.Select(x => (IReadOnlyList<DeckEntry>)x.ToList()).ToList(),
            _side.Select(x => (IReadOnlyList<DeckEntry>)x.ToList()).ToList(), _games.ToList(), log, DateTime.UtcNow) { Kept = true, Seen = [Seen(0), Seen(1)] });
        _kept = true;
        Close();
        return true;
    }

    /// <summary>Saves where the match stands, so it can be resumed (<paramref name="currentLog"/>: the game in progress's).</summary>
    void Save(string currentLog)
    {
        if (_store is null || _kept)
            return;
        try
        {
            _store.Save(new MatchRecord(Id, _setup with { Seed = Seed }, _main.Select(x => (IReadOnlyList<DeckEntry>)x.ToList()).ToList(),
                _side.Select(x => (IReadOnlyList<DeckEntry>)x.ToList()).ToList(), _games.ToList(), currentLog, DateTime.UtcNow) { Seen = [Seen(0), Seen(1)] });
        }
        catch (IOException)
        {
            // Not saved: the match plays on, and a restart just won't find it.
        }
    }

    public void Start()
    {
        _thread = new Thread(Run, 64 * 1024 * 1024) { IsBackground = true, Name = $"match {Id}" };
        _thread.Start();
    }

    public MatchStatus Status() => new(Id, _phase, _gameNumber, _setup.BestOf, _score.ToList(),
        _seats.Select(s => new SeatStatus(s.Index, s.Name, s.IsHuman, (s as BotSeat)?.Spec, _decks[s.Index].Id, _decks[s.Index].Archetype, _main[s.Index], _side[s.Index], _submitted[s.Index]) { Seen = _gameNumber > 1 ? Seen(s.Index) : null }).ToList(),
        _games.ToList(), _error, _setup.Debug) { Aids = Aided ? new(_seats.OfType<HumanSeat>().Any(x => x.Piloted), _seats.OfType<HumanSeat>().FirstOrDefault()?.PilotPause) : null };

    IReadOnlyList<string> Seen(int seat)
    {
        lock (_lines)
            return [.. _seen[seat]];
    }

    List<DeckEntry> Runnable(IEnumerable<DeckEntry> entries) => entries.Where(x => _catalog.Definition(x.Name) is not null).ToList();

    /// <summary>A human's deck for the next game: the same cards as the list they registered, moved between main deck and sideboard.</summary>
    public string SubmitDeck(int seat, IReadOnlyList<DeckEntry> main, IReadOnlyList<DeckEntry> side)
    {
        if (_phase != "sideboarding")
            return "Not sideboarding now.";
        static Dictionary<string, int> Count(IEnumerable<DeckEntry> entries) => entries.GroupBy(x => x.Name).ToDictionary(x => x.Key, x => x.Sum(e => e.Count));
        var registered = Count(_decks[seat].Main.Concat(_decks[seat].Sideboard));
        var given = Count(main.Concat(side));
        if (registered.Count != given.Count || registered.Any(x => given.GetValueOrDefault(x.Key) != x.Value))
            return "The main deck and sideboard must hold the same cards as the registered list.";
        if (main.Sum(x => x.Count) < _decks[seat].MinimumCards)
            return $"The main deck needs at least {_decks[seat].MinimumCards} cards.";
        if (main.Any(x => _catalog.Definition(x.Name) is null))
            return "The engine can't run some of the main deck's cards.";
        (_main[seat], _side[seat], _submitted[seat]) = (main.ToList(), side.ToList(), true);
        Save(null);
        if (_seats.Where(s => s.IsHuman).All(s => _submitted[s.Index]))
            _sideboarded.Set();
        _sink.Status(this, Status());
        return null;
    }

    /// <summary>The views, prompt and log a seat's connection needs to pick up where the game is (after a reload).</summary>
    public (SeatView View, PromptView Prompt, IReadOnlyList<LogLine> Lines) Snapshot(int seat)
    {
        lock (_lines)
            return (_views.GetValueOrDefault(seat), (_seats[seat] as HumanSeat)?.Pending, _lines.TryGetValue(seat, out var lines) ? lines.ToList() : []);
    }

    void Run()
    {
        var rng = new Random(Seed);
        var needed = _setup.BestOf / 2 + 1;
        int? first = null;
        // Resuming: the games finished before the restart count, and the random choices they took are taken again, so
        // the game in progress is dealt and played first by the same seat as before.
        foreach (var finished in _resume?.Games ?? [])
        {
            _gameNumber++;
            var previous = _games.LastOrDefault();
            first = previous is null ? rng.Next(2) : previous.WinnerSeat is { } pw ? 1 - pw : first;
            rng.Next();
            _games.Add(finished);
            if (finished.WinnerSeat is { } fw)
                _score[fw]++;
        }
        Save(_resume?.CurrentLog);
        try
        {
            while (_score.Max() < needed && _phase != "over")
            {
                _gameNumber++;
                // A game resumed in progress was sideboarded for already.
                var resuming = _resume?.CurrentLog is not null && _gameNumber == _resume.Games.Count + 1;
                if (_gameNumber > 1 && _seats.Any(s => s.IsHuman) && !resuming)
                {
                    Array.Clear(_submitted);
                    _sideboarded.Reset();
                    _phase = "sideboarding";
                    _sink.Status(this, Status());
                    _sideboarded.Wait();
                    // A game conceded is that game, not the match.
                    foreach (var human in _seats.OfType<HumanSeat>())
                        human.Begin();
                }
                // Game one's first player is chosen at random; after that the loser of the last game goes first.
                var last = _games.LastOrDefault();
                first = last is null ? rng.Next(2) : last.WinnerSeat is { } w ? 1 - w : first;
                var result = PlayGame(first.Value, rng.Next(), resuming ? _resume.CurrentLog : null);
                _games.Add(result);
                if (result.WinnerSeat is { } winner)
                    _score[winner]++;
                Save(null);
                if (_games.Count >= _setup.BestOf * 2)
                    break;
            }
            _phase = "over";
        }
        catch (Exception ex)
        {
            _phase = "error";
            _error = ex.ToString();
        }
        // Over (or broken): nothing to resume, unless its player left it for later.
        if (!_kept)
            _store?.Delete(Id);
        _sink.Status(this, Status());
    }

    /// <summary>The fewest cards a deck may have here: as the setup says, else forty of one drafted and sixty of any other.</summary>
    int Fewest(int seat) => _setup.Fewest ?? (_decks[seat].Format?.ToLowerInvariant() is "dsk" or "blb" or "limited" or "draft" or "sealed" ? 40 : 60);

    /// <param name="resumeLog">The log of this game from before a restart: its answers are given again first, and it's written over.</param>
    GameResult PlayGame(int firstSeat, int seed, string resumeLog = null)
    {
        _seatOfPlayer = [firstSeat, 1 - firstSeat];
        _published = 0;
        _game = null;
        _answered.Clear();
        _replay.Clear();
        lock (_answered)
            _redo.Clear();
        _reorderAt = -1;
        _reorderCut = null;
        _settled = 0;
        ResetPublished();
        var order = _seatOfPlayer.Select(i => _seats[i]).ToList();
        // The sideboard is outside the game, where a wish finds it (the cards of it the engine can run).
        var decks = order.Select(s => new Deck(s.Name, _catalog.Cards(_main[s.Index]), _catalog.Cards(Runnable(_side[s.Index] ?? [])), Fewest(s.Index))).ToList();
        foreach (var seat in _seats)
        {
            (seat as BotSeat)?.NewGame();
            (seat as HumanSeat)?.NewGame();
            (seat as HumanSeat)?.Stops.Rewound();
            seat.Clock = _setup.ClockMinutes is { } minutes ? new ChessClock(TimeSpan.FromMinutes(minutes)) : null;
        }
        _resumed.Clear();
        (_resumedGiven, _resumedTotal, _resumedAll) = (0, 0, false);
        var started = DateTime.UtcNow;
        if (resumeLog is not null && File.Exists(resumeLog))
        {
            try
            {
                GameLogWriter.WhenFree(resumeLog);
                var (was, answers) = MatchStore.ReadLog(resumeLog);
                // The same deal (seed) and the same game of the match, or it isn't this game.
                if (was.Seed == seed && was.GameNumber == _gameNumber && was.MatchId == Id)
                {
                    started = was.StartedUtc;
                    foreach (var answer in answers)
                        _resumed.Enqueue(answer);
                    _resumedTotal = answers.Count;
                }
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or System.Text.Json.JsonException)
            {
                // Unreadable: the game starts again from its deal.
            }
        }
        GameStartedUtc = started;
        var header = new GameHeader(1, Id, _gameNumber, seed, _engineCommit, _settings.RulesPath, started, _setup.StartingLife, 7, _setup.Mulligans, _settings.MaxTurns,
            order.Select((s, p) => new PlayerHeader(p, s.Index, s.Name, s.IsHuman ? "human" : "bot", (s as BotSeat)?.Spec, _decks[s.Index].Id, decks[p].Cards.Select(c => c.Name).ToList(), decks[p].Sideboard?.Select(c => c.Name).ToList())).ToList(),
            order.Select((s, p) => (s, p)).Where(x => x.s.IsHuman).Select(x => x.p).ToList(),
            _setup.Seats.Any(x => x.Life is not null) ? order.Select(s => _setup.Seats[s.Index].Life ?? _setup.StartingLife).ToList() : null,
            _setup.Seats.Any(x => x.Ahead is not null) ? order.Select(s => _setup.Seats[s.Index].Ahead).ToList() : null, _setup.House is { Count: > 0 } ? _setup.House : null,
            decks.Any(x => x.MinimumCards != 60) ? decks.Select(x => x.MinimumCards).ToList() : null);
        lock (_writerLock)
        {
            _writer = new GameLogWriter(_settings.LogsFolder, header);
            _header = header;
        }
        _phase = "playing";
        Save(_writer.Path);
        _sink.Status(this, Status());

        int? winnerSeat = null;
        string reason;
        try
        {
            while (true)
            {
                try
                {
                    // Start already asks for decisions (mulligans), which hand the seats the game before it's returned here.
                    _game = Game.Start(decks, order, seed, startingLife: _setup.StartingLife, mulligans: _setup.Mulligans, lives: header.Lives, ahead: header.HeadStarts(_catalog), house: SeatAhead.House(_catalog, header.House));
                    // "Name a nonland card": any card the server knows may be named, not only those seen.
                    _game.CardNamed = _catalog.Definition;
                    _game.TapsForManaByHand = header.TapsForManaByHand.Select(p => new PlayerId(p)).ToImmutableHashSet();
                    _game.Run(_settings.MaxTurns);
                    break;
                }
                catch (GameRewound)
                {
                    // The same game again from the same seed, every answer replayed up to the human's last one of their
                    // own, which they're asked again; the bots think afresh from there.
                    // A redo replays what the last undo took back as well, back to where the player was.
                    List<Answered> replay;
                    lock (_answered)
                    {
                        if (_reorderCut is { } reorder)
                            replay = _answered.Take(reorder).ToList();
                        else if (_redoing && _redo.Count > 0)
                            replay = [.. _answered, .. _redo.Pop()];
                        else
                        {
                            var cut = Math.Max(0, BeforeLast());
                            replay = _answered.Take(cut).ToList();
                            if (Aided)
                                _settled = cut;
                            else
                                _redo.Push(_answered.Skip(cut).ToList());
                        }
                        _settled = Math.Min(_settled, replay.Count);
                        _redoing = false;
                        _reorderCut = null;
                        _reorderAt = -1;
                    }
                    _answered.Clear();
                    _replay.Clear();
                    foreach (var answer in replay)
                        _replay.Enqueue(answer);
                    foreach (var seat in _seats)
                        (seat as BotSeat)?.NewGame();
                    foreach (var seat in _seats.OfType<HumanSeat>())
                        seat.NewGame();
                    ResetPublished();
                    lock (_writerLock)
                    {
                        _writer.Dispose();
                        _writer = new GameLogWriter(_settings.LogsFolder, header);
                    }
                }
            }
            var ended = _game?.Log.OfType<GameEnded>().LastOrDefault();
            winnerSeat = _game?.State.Winner is { } w ? _seatOfPlayer[w.Value] : null;
            reason = ended?.Reason ?? "ended";
        }
        catch (GameAbandoned abandoned)
        {
            winnerSeat = 1 - abandoned.LoserSeat;
            reason = $"{_seats[abandoned.LoserSeat].Name} {abandoned.Message}";
        }
        catch (Exception ex)
        {
            reason = "engine error: " + ex.Message;
            _error = ex.ToString();
        }
        if (_game is not null)
            Publish(_game, null, final: true);
        lock (_writerLock)
        {
            if (_game is not null)
                _writer.Events(_game.Log);
            _writer.End(winnerSeat is { } ws ? Array.IndexOf(_seatOfPlayer, ws) : null, winnerSeat, reason, _game?.State.Turn ?? 0);
            _writer.Dispose();
        }
        foreach (var seat in _seats)
        {
            seat.Clock?.Stop();
            (seat as BotSeat)?.GameOver();
        }
        return new GameResult(_gameNumber, winnerSeat, reason, _game?.State.Turn ?? 0, _writer.Path);
    }

    /// <summary>What's been shown of the game, forgotten: the next publish sends its whole log again (from line 0, which the client takes as a new log).</summary>
    void ResetPublished()
    {
        _published = 0;
        _republished = true;
        _step = null;
        _skipped.Clear();
        _stackSources.Clear();
        _unheld.Clear();
        lock (_lines)
        {
            _lines.Clear();
            _views.Clear();
        }
    }

    /// <summary>
    /// Debug: takes the game back to before <paramref name="seat"/>'s last action of its own (not one made for it), undoing
    /// whatever the bot did since. False when there's nothing to take back or the match isn't a debug match. In a larger game's
    /// duel (<see cref="MatchSetup.PartOf"/>) it is one step: what was before it stays, until the player has done something new.
    /// Either way the cards lie as they lay: whoever drew one and takes that back draws the same one again.
    /// </summary>
    public bool Undo(int seat)
    {
        if (_phase != "playing" || _seats.ElementAtOrDefault(seat) is not HumanSeat human)
            return false;
        if (Aided ? !CanUndo(human) : !_setup.Debug)
            return false;
        lock (_answered)
            if (!_answered.Any(x => x.Seat == seat && !x.Automatic))
                return false;
        human.Rewind(askAgain: true);
        return true;
    }

    /// <summary>Whether the player of a larger game's duel has a step to take back: nobody plays for them, and they have done something since the last one.</summary>
    internal bool CanUndo(HumanSeat human)
    {
        if (!Aided || human.Piloted)
            return false;
        lock (_answered)
            return BeforeLast() is var cut and >= 0 && cut >= _settled;
    }

    /// <summary>How many answers are left once the player's last one of their own is taken back, or -1 where there is none.</summary>
    int BeforeLast()
    {
        var cut = LastOwnAnswer(_answered.Count);
        // A cast or activation the player backed out of changed nothing: taking it back goes on to the
        // answer before it (tapping the land for it, say), not to its choice of targets asked again.
        if (cut >= 0 && _answered[cut].Response.Cancel)
        {
            var backedOut = _answered.FindLastIndex(cut, x => x.Seat == _answered[cut].Seat && x.Action && !x.Automatic);
            if (backedOut >= 0)
                cut = LastOwnAnswer(backedOut) is var before and >= 0 ? before : backedOut;
        }
        // Nor did a land tapped by hand and untapped again. (In a debug match the next undo taps it once more.)
        for (var untapped = 0; Aided && cut >= 0 && (_answered[cut].Mana < 0 || _answered[cut].Mana > 0 && untapped > 0); cut = LastOwnAnswer(cut))
            untapped -= _answered[cut].Mana;
        return cut;
    }

    /// <summary>
    /// A bot sits in for the player of a larger game's duel, or gets up again. It is one like their opponent, which guesses at hidden cards as
    /// that one does, and the player may take over at any time. False where that isn't offered.
    /// </summary>
    public bool Autoplay(int seat, bool on)
    {
        if (!Aided || _seats.ElementAtOrDefault(seat) is not HumanSeat human || _setup.Seats.Select(x => x.Bot).FirstOrDefault(x => x is not null) is not { } spec)
            return false;
        if (human.Piloted == on)
            return true;
        human.Pilot(on ? () => Bots.BotFactory.Create(spec, Seed + 104729 * (seat + 1) + _gameNumber, _botDeckModel) : null);
        if (_phase is not ("over" or "error"))
            _sink.Status(this, Status());
        return true;
    }

    /// <summary>The longest one may have every move shown while a bot sits in.</summary>
    public const int LongestPause = 5000;

    /// <summary>How long (ms) the screen holds after each move while a bot sits in for the player; at 0 the bots play as fast as they think. It counts at once, for the move being shown too. False where that isn't offered.</summary>
    public bool SetAutoplayPause(int seat, int pause)
    {
        if (!Aided || _seats.ElementAtOrDefault(seat) is not HumanSeat human)
            return false;
        human.PilotPause = Math.Clamp(pause, 0, LongestPause);
        return true;
    }

    /// <summary>For whoever works on a larger game: ends the game being played as won or lost by <paramref name="seat"/>, the loser having conceded. False where that isn't offered.</summary>
    public bool EndAs(int seat, bool won)
    {
        if (!Aided || _phase != "playing" || _seats.ElementAtOrDefault(seat) is not HumanSeat human)
            return false;
        human.Abandon("conceded", won ? 1 - seat : seat);
        return true;
    }

    // The triggers last put on the stack in the default order for the human: the ordering answer's place among the answers
    // (-1: none) and the log's length then. Reorder rewinds to it while none of them has begun to resolve.
    int _reorderAt = -1;
    int _reorderLog;
    int? _reorderCut;

    /// <summary>
    /// Whether the triggers last ordered for the player by default may still be ordered again: none has begun to resolve,
    /// and nothing has been cast or activated since.
    /// </summary>
    internal bool CanReorder(Game game)
    {
        if (_reorderAt < 0 || game is null)
            return false;
        for (var i = _reorderLog; i < game.Log.Count; i++)
            if (game.Log[i] is ResolutionBegan or SpellCast or AbilityActivated)
                return false;
        return true;
    }

    /// <summary>
    /// "Change stack resolution order": takes the game back to where the player's triggers were put on the stack in the
    /// default order, and asks them for the order (shown as the cards). False when that's no longer possible.
    /// </summary>
    public bool Reorder(int seat)
    {
        if (_phase != "playing" || _seats.ElementAtOrDefault(seat) is not HumanSeat human || !CanReorder(_game))
            return false;
        lock (_answered)
        {
            if (_reorderAt < 0 || _reorderAt >= _answered.Count || _answered[_reorderAt].Seat != seat)
                return false;
            _reorderCut = _reorderAt;
        }
        human.AskOrder = true;
        human.Rewind();
        return true;
    }

    /// <summary>The last answer before <paramref name="end"/> a human seat gave of its own (not one made for it), or -1.</summary>
    int LastOwnAnswer(int end) => end <= 0 ? -1 : _answered.FindLastIndex(end - 1, x => _seats[x.Seat].IsHuman && !x.Automatic);

    /// <summary>
    /// Debug: puts back what the last <see cref="Undo"/> took back (Ctrl+Y), as long as the player hasn't answered anything
    /// since. False when there's nothing to put back.
    /// </summary>
    public bool Redo(int seat)
    {
        if (!_setup.Debug || _phase != "playing" || _seats.ElementAtOrDefault(seat) is not HumanSeat human)
            return false;
        lock (_answered)
        {
            if (_redo.Count == 0)
                return false;
            _redoing = true;
        }
        human.Rewind();
        return true;
    }

    /// <summary>
    /// While a resumed game is replayed (or a rewound one): the answer this seat gave before. A resumed game's answers are
    /// checked against what the engine asks now; at the first that no longer fits (the engine changed since), the rest
    /// are dropped and the game goes on from there, played afresh.
    /// </summary>
    internal bool Replayed(Game game, Seat seat, Decision decision, out DecisionResponse response, out bool automatic)
    {
        if (_resumed.Count > 0)
        {
            var saved = _resumed.Peek();
            // (Saved when the division of damage was asked one number at a time.)
            if (decision is DivideDamage divide && saved.Seat == seat.Index && saved.Prompt?.Kind == "number")
            {
                automatic = saved.Automatic;
                response = RecordedResponse.FromNumbers(divide, () =>
                {
                    if (_resumed.Count == 0)
                        return 0;
                    _resumedGiven++;
                    return _resumed.Dequeue().Response.Number;
                });
                _resumedAll = _resumed.Count == 0;
                return true;
            }
            // (Saved before companions could be revealed: none was.)
            if (decision is ChooseTargets { Prompt: Game.CompanionPrompt } && saved.Prompt?.Text != Game.CompanionPrompt)
            {
                (response, automatic) = (new DecisionResponse(Targets: []), true);
                return true;
            }
            var fit = saved.Seat == seat.Index ? Refit(game.State, decision, saved) : null;
            if (fit is not null)
            {
                _resumed.Dequeue();
                _resumedGiven++;
                _resumedAll = _resumed.Count == 0;
                (response, automatic) = (fit, saved.Automatic);
                return true;
            }
            game.Emit(new Note($"Resumed after a server restart: {_resumedGiven} of {_resumedTotal} decisions replayed. The engine has changed since and asks something else here, so the game goes on from this point."));
            _resumed.Clear();
        }
        else if (_resumedAll)
        {
            _resumedAll = false;
            game.Emit(new Note($"Resumed after a server restart: all {_resumedTotal} decisions replayed."));
        }
        if (_replay.Count == 0)
        {
            (response, automatic) = (null, false);
            return false;
        }
        var next = _replay.Dequeue();
        if (next.Seat != seat.Index)
            throw new InvalidOperationException($"The replay went astray: seat {seat.Index} was asked where seat {next.Seat} answered.");
        (response, automatic) = (next.Response, next.Automatic);
        return true;
    }

    /// <summary>
    /// A recorded answer as it applies to the decision the engine asks now, or null when it doesn't: another kind of
    /// question, the chosen action no longer offered (it's found by what it is, not where it was in the list), or a
    /// choice among other candidates.
    /// </summary>
    internal static DecisionResponse Refit(GameState state, Decision decision, ResumedAnswer answer)
    {
        var now = Prompts.ToPrompt(0, state, decision);
        var was = answer.Prompt;
        var response = answer.Response;
        if (was is null || now.Kind != was.Kind || now.Player != was.Player)
            return null;
        static bool Same<T>(IReadOnlyList<T> a, IReadOnlyList<T> b) => (a ?? []).ToHashSet().SetEquals(b ?? []);
        switch (now.Kind)
        {
            case "action":
                var chosen = was.Actions?.FirstOrDefault(x => x.Index == response.Index);
                var offered = chosen is null ? null : now.Actions?.FirstOrDefault(x => x.Kind == chosen.Kind && x.Object == chosen.Object && x.Text == chosen.Text
                    && x.Alternative == chosen.Alternative && x.AbilityIndex == chosen.AbilityIndex && x.Face == chosen.Face && x.Back == chosen.Back);
                return offered is null ? null : response with { Index = offered.Index };
            case "choose" when response.Text is not null:
                return now.AnyName is not null ? response : null;
            case "choose":
                var choice = was.Choices?.ElementAtOrDefault(response.Index);
                var at = choice is null || now.Choices is null ? -1 : now.Choices.ToList().IndexOf(choice);
                return at < 0 ? null : response with { Index = at };
            case "divide":
                return now.Max == was.Max && now.Source == was.Source && Same(now.Shares, was.Shares) ? response : null;
            default:
                // Targets, attackers, blockers, the cards to bottom: the same question over the same candidates.
                return now.Min == was.Min && now.Max == was.Max && Same(now.Candidates, was.Candidates) && Same(now.Attackers, was.Attackers)
                    && Same(now.Defenders, was.Defenders) && Same(now.Blocks, was.Blocks) && Same(now.Choices, was.Choices) ? response : null;
        }
    }

    /// <summary>Ends the match: a human seat abandons the game it's in (a concession when <paramref name="seat"/> is given).</summary>
    public void Concede(int seat, string reason = "conceded")
    {
        if (_seats[seat] is HumanSeat human)
            human.Abandon(reason);
    }

    public void Close()
    {
        _phase = "over";
        _sideboarded.Set();
        foreach (var human in _seats.OfType<HumanSeat>())
            human.Abandon(HumanSeat.Left);
    }

    // ---- Called on the game's thread by the seats -------------------------------------------------------------

    /// <summary>The invariant checks of a playtested match (Playtest/Invariants.cs), run at each decision; null otherwise.</summary>
    public MTGDuel.Server.Playtest.InvariantMonitor Invariants { get; set; }

    /// <summary>A person has been asked for an action: a bot at the other seat may think ahead meanwhile.</summary>
    internal void ThinkWhile(Game game, ChooseAction asked)
    {
        foreach (var seat in _seats)
            (seat as BotSeat)?.ThinkWhile(game, asked);
    }

    internal void BeforeDecision(Game game, Seat seat, Decision decision)
    {
        _game = game;
        ActiveUtc = DateTime.UtcNow;
        TrackProgress(game.State);
        Invariants?.Inspect(game, decision, _gameNumber);
        Publish(game, seat);
    }

    void TrackProgress(GameState state)
    {
        var now = DateTime.UtcNow;
        var seat = _seatOfPlayer[state.ActivePlayer.Value];
        var step = state.Step.ToString();
        var last = _progress;
        _progress = last is not null && last.Game == _gameNumber && last.Turn == state.Turn && last.Step == step && last.ActiveSeat == seat
            ? last with { LastDecisionUtc = now }
            : new MatchProgress(_gameNumber, state.Turn, step, seat, _seats[seat].Name, now, now);
    }

    internal void AfterDecision(Game game, Seat seat, Decision decision, DecisionResponse response, long ms, bool automatic, bool replayed = false)
    {
        var state = game.State;
        var player = decision.Player;
        lock (_answered)
        {
            _answered.Add(new(seat.Index, response, automatic, decision is ChooseAction, decision is not ChooseAction { Paying: null } choose ? 0
                : choose.Options.ElementAtOrDefault(response.Index) switch { TapForMana => 1, UndoManaTap => -1, _ => 0 }));
            // The human's triggers ordered by default: the first of a batch is where a reorder goes back to.
            if (seat.IsHuman && automatic && decision is ChooseOne { Prompt: Game.TriggerOrderPrompt } && !CanReorder(game))
                (_reorderAt, _reorderLog) = (_answered.Count - 1, game.Log.Count);
            // A new answer of the player's own: history has changed, and what was undone can't be put back.
            if (seat.IsHuman && !automatic && _replay.Count == 0 && !replayed)
                _redo.Clear();
        }
        var prompt = Prompts.ToPrompt(++_logSeq, state, decision);
        if (seat is BotSeat bot && !replayed)
            lock (_botDecisions)
            {
                _botDecisions.Add(new BotDecision(_gameNumber, _writer?.Decisions ?? 0, state.Turn, state.Step.ToString(), seat.Index, prompt.Kind, prompt.Text,
                    Chosen(state, prompt, response), ms, bot.LastPlans));
                if (_botDecisions.Count > 400)
                    _botDecisions.RemoveRange(0, 100);
            }
        var choices = prompt.Actions?.Count ?? prompt.Candidates?.Count ?? prompt.Choices?.Count ?? prompt.Attackers?.Count ?? prompt.Blocks?.Count ?? 2;
        var observation = !automatic && choices > 1 ? ViewProjector.Project(state, player, Context()) : null;
        // Playtesting: the whole game at each human decision, so the log alone shows what the board really was.
        var whole = _setup.Debug && seat.IsHuman && !automatic ? ViewProjector.Project(state, player, Context(), revealAll: true) : null;
        lock (_writerLock)
        {
            _writer.Events(game.Log);
            _writer.Decision(player.Value, seat.Index, prompt, response, ms, automatic, observation, whole);
            if (seat.IsHuman && !automatic)
                _writer.Flush();
        }
    }

    internal void SendPrompt(HumanSeat seat, PromptView prompt) => _sink.Prompt(this, seat.Index, prompt);

    ViewProjector.Context Context() => new(Id, _gameNumber, p => _seatOfPlayer[p.Value], p => _seats[_seatOfPlayer[p.Value]].Clock?.View(), _skipped,
        (p, name) => name is not null && _printings[_seatOfPlayer[p.Value]].TryGetValue(name, out var printing) ? printing : null);

    PlayerId PlayerOf(int seat) => new(Array.IndexOf(_seatOfPlayer, seat));

    /// <summary>Whether a bot decides for this player, in its own seat or sitting in for somebody: what it does is given a moment on the screen.</summary>
    bool ByBot(PlayerId player) => _seats[_seatOfPlayer[player.Value]] is not HumanSeat { Piloted: false };

    /// <summary>Fast mode: the bot's permanent spells on the stack the screen didn't hold on, to be pointed out as they enter.</summary>
    readonly HashSet<ObjectId> _unheld = [];

    /// <summary>The game to the humans: the log lines since last time and their views. When a bot did something they should see, the screen holds a moment.</summary>
    void Publish(Game game, Seat deciding, bool final = false)
    {
        var log = game.Log;
        if (log.Count == _published && !final)
            return;
        var state = game.State;
        // What the bot did that the screen holds a moment on: a permanent spell that targets nothing, its other spells and
        // abilities (and its triggers that target), or anything else worth seeing (a land, attackers, blockers).
        var botPermanent = false;
        var botStacked = false;
        var botActed = false;
        var humans = _seats.OfType<HumanSeat>().ToList();
        // Fast mode: a permanent spell none of the humans can answer now goes straight onto the battlefield.
        bool? straight = null;
        bool Straight() => straight ??= humans.Count > 0 && humans.All(h => h.Stops.Settings.FastMode
            && StopPolicy.OnlyPass(state, PlayerOf(h.Index), game.LegalActions(PlayerOf(h.Index))));
        var newLines = humans.ToDictionary(h => h.Index, _ => new List<LogLine>());
        for (var i = _published; i < log.Count; i++)
        {
            var e = log[i];
            Track(e);
            var bots = e switch
            {
                SpellCast c => ByBot(c.Item.Controller),
                AbilityActivated a => ByBot(a.Item.Controller),
                Triggered t => t.Item.Targets.Count > 0 && ByBot(t.Item.Controller),
                _ => false,
            };
            if (bots && e is SpellCast { Item.Spell: { } cast } && state.Object(cast) is { Zone: Zone.Stack, Card.IsPermanentCard: true } && Straight())
                _unheld.Add(cast);
            else if (bots && e is SpellCast { Item: { Targets.Count: 0, Spell: { } spell } } && state.Object(spell)?.Card.IsPermanentCard == true)
                botPermanent = true;
            else
                botStacked |= bots;
            botActed |= e switch
            {
                LandPlayed l => ByBot(l.Player),
                AttackersDeclared a => ByBot(a.Player),
                BlockersDeclared b => b.Blocks.Count > 0 && ByBot(b.Player),
                _ => false,
            };
            foreach (var human in humans)
                if (LogFormatter.Format(i, e, state, PlayerOf(human.Index), human.RevealAll, i > 0 ? log[i - 1] : null, _step, log) is { } line)
                    newLines[human.Index].Add(line);
        }
        _published = log.Count;
        // The whole log again after a rewind (Ctrl+Z): what the bot did there was seen already, so the screen doesn't hold.
        var republished = _republished;
        _republished = false;
        var entered = _unheld.Where(x => state.Object(x)?.Zone == Zone.Battlefield).Select(x => x.Value).ToList();
        _unheld.RemoveWhere(x => state.Object(x)?.Zone != Zone.Stack);
        foreach (var human in humans)
        {
            var view = ViewProjector.Project(state, PlayerOf(human.Index), Context(), human.RevealAll);
            lock (_lines)
            {
                _views[human.Index] = view;
                foreach (var name in ViewProjector.SeenBy(state, PlayerOf(human.Index)))
                    if (_telling[1 - human.Index].TryGetValue(name, out var card))
                        _seen[1 - human.Index].Add(card);
                if (!_lines.TryGetValue(human.Index, out var all))
                    _lines[human.Index] = all = [];
                all.AddRange(newLines[human.Index]);
            }
            if (newLines[human.Index].Count > 0)
                _sink.Log(this, human.Index, newLines[human.Index]);
            // (Only as it's sent now: a page that reconnects isn't shown it again.)
            _sink.View(this, human.Index, entered.Count > 0 ? view with { Entered = entered } : view);
        }
        if (!final && !republished)
            Hold(() => PauseFor(botPermanent, botStacked, botActed, humans, _settings.BotActionDelayMs));
    }

    /// <summary>Waits as long as is wanted, which may come to be less or more meanwhile.</summary>
    static void Hold(Func<int> wanted)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (wanted() - (int)watch.ElapsedMilliseconds is > 0 and var left)
            Thread.Sleep(Math.Min(left, 50));
    }

    /// <summary>
    /// How long (ms) the screen holds after the bot acted: <paramref name="usual"/> for a land, attackers or blockers, and
    /// for what it put on the stack. Where every human has turned stack pauses down, a permanent spell that targets nothing
    /// doesn't hold at all, and its other spells and abilities hold for the time they chose (where they can respond, their
    /// prompt stops anyway). While bots sit in for everyone it holds as long as was set for that, whatever was done.
    /// </summary>
    public static int PauseFor(bool botPermanent, bool botStacked, bool botActed, IReadOnlyList<HumanSeat> humans, int usual)
    {
        if (humans.Count == 0)
            return 0;
        if (humans.All(h => h.Piloted) && humans.Max(h => h.PilotPause) is { } set)
            return botPermanent || botStacked || botActed ? set : 0;
        var quiet = humans.All(h => h.Stops.Settings.NoStackPauses);
        var pause = botActed ? usual : 0;
        if (botStacked)
            pause = Math.Max(pause, quiet ? humans.Max(h => Math.Clamp(h.Stops.Settings.StackPauseMs, 0, 5000)) : usual);
        if (botPermanent && !quiet)
            pause = Math.Max(pause, usual);
        return pause;
    }

    /// <summary>What resolves where, so an effect the engine skips is pinned to the card it came from.</summary>
    /// <summary>The step the events being published happened in, followed through them.</summary>
    Step? _step;

    /// <summary>Whether the next publish sends the log from the start again (a rewound game), with nothing new to hold the screen for.</summary>
    bool _republished;

    void Track(GameEvent e)
    {
        if (e is StepBegan began)
            _step = began.Step;
        switch (e)
        {
            case SpellCast c:
                Remember(c.Item);
                break;
            case AbilityActivated a:
                Remember(a.Item);
                break;
            case Triggered t:
                Remember(t.Item);
                break;
            case ResolutionBegan r:
                _resolving = r.StackId;
                break;
            case Resolved:
                _resolving = null;
                break;
            case EffectSkipped s when _resolving is { } id && _stackSources.TryGetValue(id, out var source):
                if (!_skipped.TryGetValue(source, out var list))
                    _skipped[source] = list = [];
                if (!list.Contains(s.Kind))
                    list.Add(s.Kind);
                break;
        }

        void Remember(StackItem item)
        {
            if ((item.Spell ?? item.Source) is { } source)
                _stackSources[item.Id] = source;
        }
    }

    /// <summary>
    /// A bug report from a seat, bound to where the game is now (see <see cref="BugReports"/>). Called from the hub's
    /// thread: the game's state is immutable and read once; its log only grows, so the events up to the count read
    /// first are settled.
    /// </summary>
    /// <param name="source">Who filed it when not the player: "ai-playtest" for the assistant playing the seat.</param>
    /// <param name="at">
    /// Where in the game the report is about, when not where the game is now: an auditor reads a finished game, so its
    /// report is bound to the log line it cites (its turn and step, and the log copy cut at the decision after it).
    /// </param>
    /// <param name="extra">More top-level fields for the report (the agent that filed it).</param>
    public BugReportSaved ReportBug(int seat, BugReportInput input, string source = null, ReportPosition at = null, JsonObject extra = null)
    {
        var kind = BugReportKinds.Parse(input.Category)
            ?? throw new ArgumentException($"Choose what kind of report this is: {string.Join(", ", BugReportKinds.All.Select(BugReportKinds.Label))}.");
        var game = _game;
        var state = game?.State;
        var eventCount = game?.Log.Count ?? 0;
        var report = new JsonObject
        {
            ["title"] = string.IsNullOrWhiteSpace(input.Title) ? "(untitled)" : input.Title.Trim(),
            ["description"] = input.Description ?? "",
            ["category"] = kind,
            ["source"] = source,
            ["game"] = _setup.PartOf,
            ["createdUtc"] = DateTime.UtcNow,
            ["reporter"] = new JsonObject { ["seat"] = seat, ["name"] = _seats.ElementAtOrDefault(seat)?.Name },
            ["client"] = input.Client is { } client ? JsonNode.Parse(client.GetRawText()) : null,
            ["match"] = BugReports.Node(Status()),
        };
        string logPath;
        lock (_writerLock)
        {
            _writer?.Flush();
            logPath = _writer?.Path;
            report["header"] = BugReports.Node(_header);
            report["position"] = new JsonObject
            {
                ["matchId"] = Id,
                ["gameNumber"] = _gameNumber,
                ["log"] = logPath is null ? null : Path.GetFileName(logPath),
                // Replaying the log's first `decisions` answers (and `events` events) reaches this moment.
                ["decisions"] = _writer?.Decisions ?? 0,
                ["events"] = eventCount,
                ["turn"] = state?.Turn ?? 0,
                ["step"] = state?.Step.ToString(),
                ["activePlayer"] = state?.ActivePlayer.Value,
                ["priority"] = state?.Priority.Value,
                ["reporterPlayer"] = state is null ? null : PlayerOf(seat).Value,
            };
            if (at is not null && report["position"] is JsonObject position)
            {
                position["turn"] = at.Turn;
                position["step"] = at.Step;
                position["events"] = at.Events;
                position["decisions"] = at.Decisions;
                position["logIndex"] = at.LogIndex;
                position["boundTo"] = "logIndex";
            }
        }
        if (extra is not null)
            foreach (var (key, value) in extra.ToList())
            {
                extra.Remove(key);
                report[key] = value;
            }
        if (state is not null)
        {
            try
            {
                report["state"] = BugReports.Node(ViewProjector.Project(state, PlayerOf(seat), Context(), revealAll: true));
            }
            catch (Exception ex)
            {
                report["stateError"] = ex.ToString();
            }
            var upTo = Math.Min(eventCount, at?.Events ?? eventCount);
            var events = new JsonArray();
            for (var i = Math.Max(0, upTo - 200); i < upTo; i++)
                events.Add(EventJson.Event(game.Log[i]));
            report["recentEvents"] = new JsonObject { ["from"] = Math.Max(0, upTo - 200), ["events"] = events };
            if (at is not null)
                report["stateIsFrom"] = "when the report was filed, after the game; the report is bound to its log index (position), where its log copy ends";
        }
        var (view, prompt, lines) = Snapshot(seat);
        report["seen"] = BugReports.Node(view);
        report["prompt"] = BugReports.Node(prompt);
        report["recentLog"] = BugReports.Node((at is null ? lines : lines.Where(x => x.Index <= at.LogIndex).ToList()).TakeLast(100).ToList());
        return BugReports.Write(_settings.ReportsFolder, report, Id, _gameNumber, at?.Turn ?? state?.Turn ?? 0, logPath, at?.Decisions);
    }

    /// <summary>
    /// Debug: show a seat every hidden card from now on (the bot is unaffected). The seat's view is sent again at once, so
    /// it shows while the game waits on the player (peeking at the bot's hand).
    /// </summary>
    public void SetRevealAll(int seat, bool on)
    {
        if (_seats[seat] is not HumanSeat human)
            return;
        human.RevealAll = on;
        if (_game?.State is not { } state)
            return;
        var view = ViewProjector.Project(state, PlayerOf(seat), Context(), on);
        lock (_lines)
            _views[seat] = view;
        _sink.View(this, seat, view);
    }

    public HumanSeat Human(int seat) => _seats.ElementAtOrDefault(seat) as HumanSeat;

    public BotSeat Bot(int seat) => _seats.ElementAtOrDefault(seat) as BotSeat;

    // What the debug assistant reads (Assistant/DuelAssistantTools.cs): the match as the player can't see it.

    readonly List<BotDecision> _botDecisions = [];

    public bool Debug => _setup.Debug;

    /// <summary>The bots' recent decisions, oldest first, with what a searching bot weighed for each.</summary>
    public IReadOnlyList<BotDecision> BotDecisions()
    {
        lock (_botDecisions)
            return _botDecisions.ToList();
    }

    /// <summary>What the seat's player would have drawn next, the top card first, once the game is over (as MTGO shows it), a concession included; nothing before.</summary>
    public IReadOnlyList<ObjectView> NextCards(int seat) => _game?.State is { } state && (state.Over || _games.Count >= _gameNumber) ? ViewProjector.Library(state, PlayerOf(seat), Context()) : [];

    /// <summary>The game as it is now with nothing hidden, from the seat's side; null between games.</summary>
    /// <summary>What the seat's player may see: their hand, not the opponent's (a playtester plays from this).</summary>
    public SeatView PlayerView(int seat) => _game?.State is { } state ? ViewProjector.Project(state, PlayerOf(seat), Context()) : null;

    public SeatView WholeView(int seat) => _game?.State is { } state ? ViewProjector.Project(state, PlayerOf(seat), Context(), revealAll: true) : null;

    /// <summary>The engine's events <paramref name="from"/> on (at most <paramref name="count"/>), as the game log records them.</summary>
    public (int Total, IReadOnlyList<JsonNode> Events) Events(int from, int count)
    {
        var log = _game?.Log;
        if (log is null)
            return (0, []);
        var total = log.Count;
        from = Math.Clamp(from, 0, total);
        var events = new List<JsonNode>();
        for (var i = from; i < Math.Min(total, from + count); i++)
        {
            var node = EventJson.Event(log[i]);
            if (node is JsonObject o)
                o["index"] = i;
            events.Add(node);
        }
        return (total, events);
    }

    /// <summary>The game's log file, written out to this moment; null between games.</summary>
    /// <summary>The file name of the current (or last) game's log, without flushing it.</summary>
    public string FlushedLogName() => _writer?.Path is { } path ? Path.GetFileName(path) : null;

    public string FlushedLog()
    {
        lock (_writerLock)
        {
            _writer?.Flush();
            return _writer?.Path;
        }
    }

    /// <summary>A bot's answer in words: the action, the targets or attackers by name, the choice.</summary>
    static string Chosen(GameState state, PromptView prompt, DecisionResponse response)
    {
        string Name(int id) => (state.Object(new ObjectId(id)) ?? state.LastKnownOf(new ObjectId(id)))?.Card.Name is { } name ? $"{name} #{id}" : $"#{id}";
        string Target(TargetView t) => t.Player is int p ? state.Player(new PlayerId(p)).Name : t.Object is int o ? Name(o) : "?";
        var r = RecordedResponse.From(response);
        if (r.Cancel)
            return "backed out";
        return prompt.Kind switch
        {
            "action" => prompt.Actions?.FirstOrDefault(x => x.Index == r.Index)?.Text ?? $"option {r.Index}",
            "targets" => r.Targets is { Count: > 0 } targets ? string.Join(", ", targets.Select(Target)) : "no targets",
            "attackers" when response.Attacks is { Count: > 0 } attacks => string.Join(", ", attacks.Select(a => $"{Name(a.Attacker.Value)} at {Target(ViewProjector.Target(a.Defender))}")),
            "attackers" or "bottom" => r.Objects is { Count: > 0 } objects ? string.Join(", ", objects.Select(Name)) : "none",
            "blockers" => r.Blocks is { Count: > 0 } blocks ? string.Join(", ", blocks.Select(b => $"{Name(b.Blocker)} blocks {Name(b.Attacker)}")) : "no blocks",
            "yesno" or "mulligan" => r.Yes ? "yes" : "no",
            "choose" => r.Text ?? prompt.Choices?.ElementAtOrDefault(r.Index) ?? $"choice {r.Index}",
            "number" => r.Number.ToString(),
            "divide" => string.Join(", ", (prompt.Shares ?? []).Select((x, i) => $"{r.Amounts?.ElementAtOrDefault(i) ?? x.Suggested} to {Name(x.Object)}")),
            _ => System.Text.Json.JsonSerializer.Serialize(r, EventJson.Options),
        };
    }
}
