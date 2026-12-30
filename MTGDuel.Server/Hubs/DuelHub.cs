using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Play;
using MTGDuel.Server.Views;

namespace MTGDuel.Server.Hubs;

/// <summary>The matches being played, by id.</summary>
public sealed class MatchRegistry(Lazy<DeckCatalog> catalog, DuelSettings settings, IHubContext<DuelHub> hub, EngineInfo engine, Lazy<UserDecks> userDecks)
{
    readonly ConcurrentDictionary<string, Match> _matches = new();
    readonly MatchStore _store = new(settings.MatchesFolder);

    /// <summary>How long after a stop a match someone was at is taken up again (a publish takes a minute): later, it's taken as left.</summary>
    public static readonly TimeSpan ResumeWithin = TimeSpan.FromHours(1);

    public MatchPresence Presence { get; } = new();

    /// <summary>
    /// Raised as a match is decided (or breaks down), before its players are told, on the match's own thread: for whoever has
    /// something riding on it. Not for one closed to be gone on with later.
    /// </summary>
    public event Action<MatchStatus> Ended;

    /// <summary>Raised as a match ends for want of anyone at it.</summary>
    public event Action<string> Dropped;

    bool Playing(Match match) => Presence.Here(match.Id) || match.PlaytestSeats.Count > 0 && DateTime.UtcNow - match.ActiveUtc < MatchPresence.Idle;

    /// <summary>The matches as they stand, each with whether anyone is at it.</summary>
    public IReadOnlyList<MatchStatus> Statuses() => _matches.Values.Select(x => x.Status() with { Here = Playing(x) }).ToList();

    /// <summary>Ends the matches left for good (<see cref="MatchPresence.Abandoned"/>); how many. Asked every minute.</summary>
    public int Sweep()
    {
        var left = _matches.Values.Where(x => Presence.Abandoned(x.Id, x.PlaytestSeats.Count > 0, x.ActiveUtc, DateTime.UtcNow)).Select(x => x.Id).ToList();
        foreach (var id in left)
        {
            Discard(id);
            Dropped?.Invoke(id);
        }
        return left.Count;
    }

    /// <summary>No bot plays on for somebody who isn't looking: in the matches nobody is at any more, whoever sat in gets up.</summary>
    public void Unattended()
    {
        foreach (var match in _matches.Values.Where(x => !Presence.Here(x.Id)))
            foreach (var human in match.Seats.OfType<HumanSeat>().Where(x => x.Piloted))
                match.Autoplay(human.Index, false);
    }

    /// <summary>"Save and leave": the match kept for its player and closed; false when it's over.</summary>
    public bool SaveForLater(string id)
    {
        if (!Get(id).SaveForLater())
            return false;
        _matches.TryRemove(id, out _);
        Presence.Forget(id);
        return true;
    }

    /// <summary>The matches saved for later.</summary>
    public IReadOnlyList<MatchRecord> Saved() => _store.Kept();

    readonly Lock _continuing = new();

    /// <summary>A match saved for later taken up again; false when there's none such. Two who ask at once have the same one.</summary>
    public bool Continue(string id)
    {
        lock (_continuing)
            return _matches.ContainsKey(id) || TakeUp(id);
    }

    bool TakeUp(string id)
    {
        if (_store.Kept().FirstOrDefault(x => x.Id == id) is not { } record)
            return false;
        try
        {
            Take(record with { Kept = false });
            return true;
        }
        catch (ArgumentException ex)
        {
            throw new HubException(ex.Message);
        }
    }

    /// <summary>Deletes a match saved for later (its log stays among the saved games).</summary>
    public void DeleteSaved(string id)
    {
        if (_store.Kept().Any(x => x.Id == id))
            _store.Delete(id);
    }

    void Take(MatchRecord record)
    {
        var match = new Match(record.Setup, catalog.Value, settings, new HubSink(hub, this), engine.Commit, userDecks?.Value, _store, record);
        _matches[match.Id] = match;
        Presence.Began(match.Id, DateTime.UtcNow);
        match.Start();
    }

    readonly ManualResetEventSlim _restored = new(true);

    /// <summary>
    /// A match, or "No match". While the server is still resuming the matches it was playing (which replays their logs and
    /// can take minutes after it starts listening), a match saved to be resumed is waited for, so a playtester's call
    /// made during a restart finds its match rather than taking it for ended.
    /// </summary>
    public Match Get(string id)
    {
        if (_matches.TryGetValue(id, out var match))
            return match;
        if (!_restored.IsSet && !string.IsNullOrEmpty(id) && _store.Has(id) && _restored.Wait(TimeSpan.FromMinutes(5)) && _matches.TryGetValue(id, out match))
            return match;
        throw new HubException($"No match {id}");
    }

    /// <summary>
    /// Waits until the matches being played when the server stopped are taken up again. The page asks which matches there are as soon as the new
    /// build answers, a second after a publish; the rules load for ten more, and it took its own match for gone and showed the setup screen.
    /// </summary>
    public void AwaitRestored() => _restored.Wait(TimeSpan.FromMinutes(5));

    /// <summary>Says matches are about to be resumed (<see cref="Restore"/>): until then, <see cref="Get"/> waits for a saved one.</summary>
    public void ExpectRestore() => _restored.Reset();

    public IEnumerable<Match> All => _matches.Values;

    public Match Create(MatchSetup setup)
    {
        Match match;
        try
        {
            match = new Match(setup, catalog.Value, settings, new HubSink(hub, this), engine.Commit, userDecks?.Value, _store);
        }
        catch (ArgumentException ex)
        {
            throw new HubException(ex.Message);
        }
        _matches[match.Id] = match;
        Presence.Began(match.Id, DateTime.UtcNow);
        match.Start();
        return match;
    }

    /// <summary>
    /// Takes up again the matches the server was playing when it stopped (each saved as it went), the game in progress
    /// replayed from its log up to where it was. One left before the server stopped, or that can't be set up again (its deck
    /// gone), is forgotten; one its player saved for later waits for them. Returns how many were resumed.
    /// </summary>
    public int Restore()
    {
        try
        {
            return RestoreSaved();
        }
        finally
        {
            _restored.Set();
        }
    }

    int RestoreSaved()
    {
        var resumed = 0;
        foreach (var record in _store.All().Where(x => !x.Kept).ToList())
        {
            if (MatchStore.LongAgo(record, DateTime.UtcNow, ResumeWithin) || _matches.ContainsKey(record.Id))
            {
                _store.Delete(record.Id);
                continue;
            }
            try
            {
                Take(record);
            }
            catch (ArgumentException)
            {
                _store.Delete(record.Id);
                continue;
            }
            resumed++;
        }
        return resumed;
    }

    /// <summary>
    /// The server is stopping: the logs of the games someone is at written out, which is what a resume replays; the others are over.
    /// </summary>
    public void FlushAll()
    {
        foreach (var match in _matches.Values)
        {
            match.FlushLog();
            if (!Playing(match) && !Presence.JustLeft(match.Id, DateTime.UtcNow))
                _store.Delete(match.Id);
            else
                _store.InPlayUntil(match.Id, DateTime.UtcNow);
        }
    }

    public void Remove(string id)
    {
        Presence.Forget(id);
        if (_matches.TryRemove(id, out var match))
            match.Close();
    }

    /// <summary>A match closed and its saved record deleted, so a restart doesn't take it up again (a stopped playtest's).</summary>
    public void Discard(string id)
    {
        Remove(id);
        _store.Delete(id);
    }

    /// <summary>Sends a match's updates to the groups of connections watching each seat ("id:seat") and the match ("id").</summary>
    sealed class HubSink(IHubContext<DuelHub> hub, MatchRegistry registry) : IMatchSink
    {
        public void View(Match match, int seat, SeatView view) => _ = hub.Clients.Group($"{match.Id}:{seat}").SendAsync("view", view);
        public void Prompt(Match match, int seat, PromptView prompt) => _ = hub.Clients.Group($"{match.Id}:{seat}").SendAsync("prompt", prompt);
        public void Log(Match match, int seat, IReadOnlyList<LogLine> lines) => _ = hub.Clients.Group($"{match.Id}:{seat}").SendAsync("log", lines);
        public void Status(Match match, MatchStatus status)
        {
            if (status.Phase is "over" or "error" && !match.Kept)
                registry.Ended?.Invoke(status);
            _ = hub.Clients.Group(match.Id).SendAsync("status", status);
        }
    }
}

/// <summary>
/// The duel's real-time channel. A client creates a match, then joins a seat: it's sent the match status, the seat's
/// view and pending prompt and the log so far, then every update. Answers, stops and the rest come back here.
/// </summary>
public sealed class DuelHub(MatchRegistry matches, Assistant.AssistantRegistry assistants) : Hub
{
    public string CreateMatch(MatchSetup setup) => matches.Create(setup).Id;

    public async Task JoinSeat(string matchId, int seat)
    {
        var match = matches.Get(matchId);
        matches.Presence.Joined(Context.ConnectionId, match.Id);
        await Groups.AddToGroupAsync(Context.ConnectionId, match.Id);
        await Groups.AddToGroupAsync(Context.ConnectionId, $"{match.Id}:{seat}");
        await Clients.Caller.SendAsync("status", match.Status());
        await CatchUp(() => match.Snapshot(seat), Clients.Caller.SendAsync);
        if (match.Human(seat) is { } human)
            await Clients.Caller.SendAsync("stops", human.Stops.Settings);
        if (assistants.Existing(match.Id, seat) is { } assistant)
            await Clients.Caller.SendAsync("assistant", assistant.State());
    }

    /// <summary>
    /// Sends a joining screen where the game is, and again whatever changed meanwhile: the game goes on as this is sent, and a prompt that came
    /// first was wiped by the older "nothing asked" sent after it (a new game hung on "Waiting for Search", its mulligan never shown).
    /// </summary>
    public static async Task CatchUp(Func<(SeatView View, PromptView Prompt, IReadOnlyList<LogLine> Lines)> snapshot, Func<string, object, CancellationToken, Task> send)
    {
        var (view, prompt, lines) = snapshot();
        if (lines.Count > 0)
            await send("log", lines, default);
        if (view is not null)
            await send("view", view, default);
        await send("prompt", prompt, default);
        while (true)
        {
            var (viewNow, promptNow, _) = snapshot();
            if (ReferenceEquals(viewNow, view) && ReferenceEquals(promptNow, prompt))
                return;
            if (!ReferenceEquals(viewNow, view))
                await send("view", viewNow, default);
            await send("prompt", promptNow, default);
            (view, prompt) = (viewNow, promptNow);
        }
    }

    /// <summary>The screen of a seat closed (another page opened): the match goes on for a while, in case it's come back to.</summary>
    public async Task LeaveSeat(string matchId, int seat)
    {
        matches.Presence.Left(Context.ConnectionId, matchId, DateTime.UtcNow);
        matches.Unattended();
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, matchId);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"{matchId}:{seat}");
    }

    public override Task OnDisconnectedAsync(Exception exception)
    {
        matches.Presence.Left(Context.ConnectionId, null, DateTime.UtcNow);
        matches.Unattended();
        return base.OnDisconnectedAsync(exception);
    }

    /// <summary>"Save and leave": the match is kept to go on with later; false when it's over.</summary>
    public bool SaveAndLeave(string matchId)
    {
        if (!matches.SaveForLater(matchId))
            return false;
        assistants.Forget(matchId);
        return true;
    }

    /// <summary>The assistants, which answer with this computer's sign-in: only for a page open on it.</summary>
    MTGDuel.Server.Assistant.AssistantRegistry Assistants => Context.GetHttpContext() is { } http && HereOnly.IsHere(http) ? assistants : throw new HubException(HereOnly.Refusal);

    /// <summary>Debug: asks the assistant, with what the screen attached (log lines, cards); false while it's still answering.</summary>
    public bool AssistantSend(string matchId, int seat, string text, List<string> context) => Assistants.For(matchId, seat).Send(text, context);

    /// <summary>Debug: stops the assistant's answer.</summary>
    public void AssistantStop(string matchId, int seat) => Assistants.Existing(matchId, seat)?.Stop();

    /// <summary>Debug: starts a new conversation with the assistant.</summary>
    public void AssistantReset(string matchId, int seat) => Assistants.Existing(matchId, seat)?.Reset();

    /// <summary>Debug: the assistant plays the seat ("play"), stops at its next move ("pause"), or ends the playtest ("stop").</summary>
    public void AssistantPlaytest(string matchId, int seat, string mode) => Assistants.For(matchId, seat).Playtest(mode);

    /// <summary>Debug: the model the assistant goes on with.</summary>
    public void AssistantModel(string matchId, int seat, string model) => Assistants.For(matchId, seat).SetModel(model);

    public void AssistantCheckIns(string matchId, int seat, bool on) => Assistants.For(matchId, seat).SetCheckIns(on);

    public void Answer(string matchId, int seat, PromptAnswer answer) => Human(matchId, seat).Answer(answer);

    public void SetStops(string matchId, int seat, StopSettings stops) => Human(matchId, seat).Stops.Settings = stops;

    /// <param name="turn">The turn on the player's screen as they pressed: one that has ended meanwhile is over with, and the next (their own attack in it) isn't passed for it.</param>
    public void SetPassMode(string matchId, int seat, PassMode mode, int turn) => Human(matchId, seat).Stops.SetMode(mode, turn);

    /// <summary>Fast mode: Ctrl pressed while the game goes on without the seat, which gets its next priority.</summary>
    public void RequestStop(string matchId, int seat) => Human(matchId, seat).RequestStop();

    public void Concede(string matchId, int seat) => matches.Get(matchId).Concede(seat);

    public void SetRevealAll(string matchId, int seat, bool on) => matches.Get(matchId).SetRevealAll(seat, on);

    /// <summary>Debug: takes the game back to before the seat's last action (Ctrl+Z); false when there's nothing to take back.</summary>
    public bool Undo(string matchId, int seat) => matches.Get(matchId).Undo(seat);

    /// <summary>In a larger game's duel: a bot sits in for the player, or gets up again; false where that isn't offered.</summary>
    public bool Autoplay(string matchId, int seat, bool on) => matches.Get(matchId).Autoplay(seat, on);

    /// <summary>In a larger game's duel: how long (ms) the screen holds after each move while a bot sits in; false where that isn't offered.</summary>
    public bool SetAutoplayPause(string matchId, int seat, int pause) => matches.Get(matchId).SetAutoplayPause(seat, pause);

    /// <summary>For whoever works on a larger game: the game being played ends as won or lost by the seat; false where that isn't offered.</summary>
    public bool EndAs(string matchId, int seat, bool won) => matches.Get(matchId).EndAs(seat, won);

    /// <summary>"Change stack resolution order": back to where the seat's triggers were ordered by default, to order them; false when too late.</summary>
    public bool Reorder(string matchId, int seat) => matches.Get(matchId).Reorder(seat);

    /// <summary>Debug: puts back what the last undo took back (Ctrl+Y), while the player hasn't answered anything since.</summary>
    public bool Redo(string matchId, int seat) => matches.Get(matchId).Redo(seat);

    public string SubmitDeck(string matchId, int seat, List<DeckEntry> main, List<DeckEntry> side) => matches.Get(matchId).SubmitDeck(seat, main, side);

    public void LeaveMatch(string matchId)
    {
        assistants.Forget(matchId);
        matches.Remove(matchId);
    }

    /// <summary>The game over: the next cards of the seat's own library, in the order they'd have been drawn; none while it's played.</summary>
    public IReadOnlyList<ObjectView> NextCards(string matchId, int seat) => matches.Get(matchId).NextCards(seat);

    /// <summary>A bug report from a seat, saved with the game's state as it is now; returns the report's file name.</summary>
    public Logs.BugReportSaved ReportBug(string matchId, int seat, Logs.BugReportInput input)
    {
        try
        {
            return matches.Get(matchId).ReportBug(seat, input);
        }
        catch (ArgumentException ex)
        {
            throw new HubException(ex.Message);
        }
    }

    HumanSeat Human(string matchId, int seat) => matches.Get(matchId).Human(seat) ?? throw new HubException($"Seat {seat} isn't a human's.");
}
