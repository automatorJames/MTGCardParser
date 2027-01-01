using System.Collections.Concurrent;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Channels;
using MTGDuel.Server;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Logs;

namespace MTGWorld.Server;

/// <summary>
/// Games to be looked at again. A game's log can be played again only as long as the engine does what it did then, so each is
/// played again as soon as it is over, and what there was to see is kept, as the player saw it and with both hands open.
/// </summary>
public sealed class Replays : IDisposable
{
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    readonly string _logs;
    readonly string _kept;
    readonly DeckCatalog _decks;
    readonly Channel<string> _due = Channel.CreateUnbounded<string>();
    readonly ConcurrentDictionary<string, Lock> _making = new();

    public Replays(DuelSettings settings, DeckCatalog decks)
    {
        (_logs, _decks) = (settings.LogsFolder, decks);
        _kept = Path.Combine(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(_logs)), "replays");
        // One at a time: nobody waits for it, and others are playing.
        _ = Task.Factory.StartNew(Work, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    async Task Work()
    {
        await foreach (var log in _due.Reader.ReadAllAsync())
            foreach (var reveal in new[] { false, true })
                try
                {
                    Of(log, reveal);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"{log} can't be kept to be looked at again: {ex.Message}");
                }
    }

    public void Keep(IReadOnlyList<string> logs)
    {
        foreach (var log in logs)
            _due.Writer.TryWrite(log);
    }

    string At(string log, bool reveal) => Path.Combine(_kept, $"{Path.GetFileNameWithoutExtension(log)}.{(reveal ? "open" : "seen")}.json.gz");

    /// <summary>Whether there is anything to look at.</summary>
    public bool Has(string log) => File.Exists(At(log, false)) || File.Exists(Path.Combine(_logs, log));

    /// <summary>The file with a game's frames, gzipped json; made now if it isn't there yet. Refuses where the log is gone or no longer plays as it did.</summary>
    public string Of(string log, bool reveal)
    {
        var at = At(log, reveal);
        lock (_making.GetOrAdd(at, _ => new()))
        {
            if (File.Exists(at))
                return at;
            var from = Path.Combine(_logs, log);
            if (!File.Exists(from))
                throw new RefusedException("Nothing is left of that game to look at.");
            // Whoever gets up in the middle of a game leaves its log open a moment longer.
            GameLogWriter.WhenFree(from);
            List<ReplayFrame> frames;
            try
            {
                frames = ReplayFrames.Build(from, _decks, 0, reveal);
            }
            catch (Exception ex) when (ex is InvalidDataException or GameReplay.Diverged)
            {
                throw new RefusedException("The rules have been mended since that game, and it can\u2019t be played again as it was.");
            }
            Directory.CreateDirectory(_kept);
            var half = at + ".half";
            using (var file = File.Create(half))
            using (var zip = new GZipStream(file, CompressionLevel.Optimal))
                JsonSerializer.Serialize(zip, frames, Json);
            File.Move(half, at, true);
            return at;
        }
    }

    public void Dispose() => _due.Writer.TryComplete();
}

/// <summary>What a visitor has drafted so far, in all of their games and from the menu, and the games of it to look at again; and drafts from the menu themselves.</summary>
public sealed class RecordsModule : IWorldModule, IDisposable
{
    readonly WorldStore _store;
    readonly Calendar _calendar;
    readonly Replays _replays;

    public RecordsModule(WorldStore store, Calendar calendar, DraftModule drafts, DuelSettings settings, DeckCatalog decks)
    {
        (_store, _calendar, _replays) = (store, calendar, new Replays(settings, decks));
        drafts.Drafts.Played += _replays.Keep;
    }

    public string Key => "records";
    public Replays Replays => _replays;

    public void Map(RouteGroupBuilder world)
    {
        world.MapPost("/practice", (HttpContext http) => new { id = Practice(Visitor.Of(http)) });
        world.MapGet("/drafts", (HttpContext http) => All(Visitor.Of(http)));
        world.MapGet("/drafts/{draft:int}", (int draft, HttpContext http) => One(Visitor.Of(http), draft));
        world.MapGet("/drafts/games/{game:int}", (int game, bool? reveal, HttpContext http) =>
        {
            var file = Game(Visitor.Of(http), game, reveal == true);
            http.Response.Headers.ContentEncoding = "gzip";
            return Results.File(file, "application/json");
        });
    }

    /// <summary>Whom the visitor drafts as from the menu: every set there is is out.</summary>
    public int Practice(Visitor who) => _store.Practice(who, _calendar.Sets.Count - 1).PlayerId;

    // ---- The records ------------------------------------------------------------------------------------------

    sealed record Row(int DraftId, int Version, bool Closed, DateTime Began, DateTime Changed, string Game);
    sealed record GameRow(int GameId, int DraftId, int Round, int Game, bool? Won, string Reason, int Turns, string LogFile, DateTime At);

    const string Theirs = "p.PlayerId in (select PlayerId from WorldPlayer where UserId = @Games or UserId is null and @Games is null)";

    /// <summary>A draft is read only once as long as it stays as it is: what it holds is most of what there is to read.</summary>
    readonly ConcurrentDictionary<int, (int Version, Draft Draft)> _read = new();

    /// <summary>Every draft of a visitor's, the latest first.</summary>
    public IReadOnlyList<DraftRecord> All(Visitor who) => [.. Read(who, null).Select(x => x.Record)];

    public DraftDetail One(Visitor who, int id) => Read(who, id) is [var (record, draft)]
        ? new(record, draft.Table[0].Pool, draft.Table[0].Deck ?? [], draft.StandingViews()) : throw new RefusedException("There is no such draft.");

    /// <summary>The file with a game of theirs, to be looked at.</summary>
    public string Game(Visitor who, int game, bool reveal) =>
        _replays.Of(_store.Together(w => w.Single<string>($"select g.LogFile from WorldDraftGame g join WorldDraft d on d.DraftId = g.DraftId join WorldPlayer p on p.PlayerId = d.PlayerId where g.GameId = @game and {Theirs}", new { game, who.Games }))
            ?? throw new RefusedException("There is no such game."), reveal);

    IReadOnlyList<(DraftRecord Record, Draft Draft)> Read(Visitor who, int? one)
    {
        var (rows, games) = _store.Together(w => (
            w.Query<Row>($"""
                select d.DraftId, d.Version, d.Closed, d.Began, d.Changed, isnull(s.Name, d.Game) Game from WorldDraft d
                join WorldPlayer p on p.PlayerId = d.PlayerId left join WorldSave s on s.PlayerId = p.PlayerId where {Theirs} and (@one is null or d.DraftId = @one) order by d.Began desc
                """, new { who.Games, one }),
            w.Query<GameRow>($"""
                select g.GameId, g.DraftId, convert(int, g.Round) Round, convert(int, g.Game) Game, g.Won, g.Reason, g.Turns, g.LogFile, g.At from WorldDraftGame g
                join WorldDraft d on d.DraftId = g.DraftId join WorldPlayer p on p.PlayerId = d.PlayerId where {Theirs} and (@one is null or d.DraftId = @one) order by g.GameId
                """, new { who.Games, one }).ToLookup(x => x.DraftId)));
        var all = new List<(DraftRecord, Draft)>();
        foreach (var x in rows)
        {
            if (!_read.TryGetValue(x.DraftId, out var known) || known.Version != x.Version)
                _read[x.DraftId] = known = (x.Version, Draft.Load(_store.Together(w => w.Single<string>("select State from WorldDraft where DraftId = @DraftId", new { x.DraftId }))));
            if (_calendar.Set(known.Draft.Set) is { } set)
                all.Add((Told(x, known.Draft, set, games[x.DraftId].ToList()), known.Draft));
        }
        return all;
    }

    DraftRecord Told(Row x, Draft draft, CardSet set, IReadOnlyList<GameRow> games)
    {
        static DateTime Utc(DateTime at) => DateTime.SpecifyKind(at, DateTimeKind.Utc);
        var matches = draft.RoundViews().Select(round => (round.Number, Table: round.Tables.Single(t => t.A == 0 || t.B == 0))).Select(m =>
        {
            var first = m.Table.A == 0;
            return new MatchRecord(m.Number, m.Table.For, first ? m.Table.NameB : m.Table.NameA, Colors(draft.Table[first ? m.Table.B : m.Table.A].Deck), m.Table.Winner is { } winner ? winner == 0 : null,
                first ? m.Table.WinsA : m.Table.WinsB, first ? m.Table.WinsB : m.Table.WinsA, m.Table.How,
                [.. games.Where(g => g.Round == m.Number).Select(g => new GameRecord(g.GameId, g.Game, g.Won, g.Reason, g.Turns, Utc(g.At), _replays.Has(g.LogFile)))]);
        });
        return new(x.DraftId, set.Code, set.Name, set.Index, draft.Practice, draft.Practice ? null : x.Game, draft.Town, Utc(x.Began), Utc(x.Changed), draft.Phase, x.Closed || draft.Phase == "over", draft.Place, draft.Games, draft.Lent,
            Colors(draft.Table[0].Deck), [.. matches]);
    }

    /// <summary>The colors of a drafted deck, by its basic lands: nobody lays fewer than three for a color they play.</summary>
    static string Colors(IReadOnlyList<DeckEntry> deck) => string.Concat(Starters.Basics.Zip("WUBRG").Where(x => deck?.Any(c => c.Name == x.First && c.Count >= 3) == true).Select(x => x.Second));

    public void Dispose() => _replays.Dispose();
}
