using Microsoft.AspNetCore.SignalR;
using MTGDuel.Server.Bots;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Hubs;
using MTGDuel.Server.Play;

namespace MTGWorld.Server;

/// <summary>Someone met who will play: what they are called, whose deck they have, how strong they are (1 to 5) and the life of their body (10 to 40), from which comes what they duel with.</summary>
/// <param name="Kind">How it is played (<see cref="Balance.Sides"/>): on the road, with a guardian, by night.</param>
/// <param name="More">Life they have beyond what is usual for the kind.</param>
/// <param name="Ahead">What they openly begin with beyond what is usual for the kind.</param>
/// <param name="House">Rules of the house, by the names of the cards that say them.</param>
public sealed record Challenge(string Rival, string Foe, int Strength, int Life, string Kind = Balance.Road, int More = 0, SeatAhead Ahead = null, IReadOnlyList<string> House = null);

/// <summary>
/// A duel for a card out of each deck. The screen joins <see cref="Match"/> on the duel hub, as seat 0. <see cref="Lands"/>
/// is how many of <see cref="Land"/> the player's deck had to be made up with. <see cref="You"/> and <see cref="Them"/> are what
/// each side begins with, and <see cref="House"/> the rules of the house, by the names of their cards.
/// </summary>
public sealed record DuelView(int Id, string Match, string Foe, string DeckName, string Yours, string Theirs, SideView You, SideView Them, IReadOnlyList<string> House, int Lands = 0, string Land = null);

/// <summary>How a duel went, or null if neither won, the card that changed hands (none for a basic land), and what the player has now.</summary>
public sealed record OutcomeView(bool? Won, string Card, PlayerView Player);

/// <summary>
/// The duels of the overworld, played on the duel server's own matches and hub within this server, for a card out of each
/// deck. What a duel is for is written down with its match, and settled here as the match ends, whatever the player's
/// screen does. A duel walked away from is kept until the player is back.
/// </summary>
public sealed class Duels
{
    readonly WorldGame _game;
    readonly WorldStore _store;
    readonly MatchRegistry _matches;
    readonly Lock _beginning = new();

    /// <summary>The decks of this world, by which a bot guesses what it is up against: it isn't told.</summary>
    public const string Format = "world";

    public Duels(WorldGame game, WorldStore store, MatchRegistry matches)
    {
        (_game, _store, _matches) = (game, store, matches);
        _matches.Ended += Settle;
    }

    /// <summary>Everyone's decks, for the catalog to have among its own.</summary>
    public static IEnumerable<(string Name, IReadOnlyList<DeckEntry> Main)> Decks =>
        [.. Rivals.All.Select(x => (x.Name, x.Deck)), .. Starters.Names.Select((x, i) => (x, Starters.Deck(i)))];

    /// <summary>
    /// How well a mob plays. The weakest go by rule of thumb; from the third on they think ahead, each stronger one
    /// further into what might happen.
    /// </summary>
    public static BotSpec Player(int strength) => strength <= 2
        ? new BotSpec("heuristic")
        : new BotSpec("search", new() { ["rollouts"] = strength switch { 3 => "16", 4 => "32", _ => "64" } });

    /// <summary>With how many towns the player has a link, each of which gives them a life on the road.</summary>
    static int Links(int player) => 0;

    static readonly HashSet<string> Named = ["Ali from Cairo", "Uncle Istvan", "Nicol Bolas", "Dakkon Blackblade", "Jedit Ojanen", "Sol'kanar the Swamp King"];

    /// <summary>What one calls a mob to its face: "the Sengir Vampire", so as to tell it from the cards of that name in its deck.</summary>
    static string Called(string foe) => Named.Contains(foe) ? foe : $"The {foe}";

    /// <summary>Sits the player down with whoever caught them. One who is in a duel already goes on with that.</summary>
    public DuelView Begin(int player, Challenge with)
    {
        lock (_beginning)
        {
            var rival = Rivals.Of(with.Rival) ?? throw new RefusedException("No one of that name plays.");
            if (Current(player) is { } already)
                return already;
            var foe = Called(with.Foe?.Trim() is { Length: > 0 } called ? called[..Math.Min(called.Length, 60)] : rival.Name);
            if (_game.Carried(player) is not { } deck)
                throw new RefusedException($"You carry no deck, so there is nothing to play. {foe} is very disappointed.");
            var (yours, theirs) = _game.Stakes(deck.Main, rival);
            var (you, them) = Balance.Sides(with, Links(player));
            var house = with.House ?? [];
            Match match;
            try
            {
                match = _matches.Create(new MatchSetup([
                    new SeatSetup("You", true, null, null, Text(deck.Main, deck.Sideboard), you.Life, you.Ahead()),
                    new SeatSetup(foe, false, Player(with.Strength), $"{Format}/{rival.Name}", Life: them.Life, Ahead: them.Ahead()),
                ], House: house.Count > 0 ? house : null));
            }
            catch (HubException ex)
            {
                throw new RefusedException(ex.Message);
            }
            try
            {
                return new DuelView(_store.Stake(player, rival.Name, yours, theirs, match.Id), match.Id, foe, rival.DeckName, yours, theirs, you, them, house, deck.Short, deck.Short > 0 ? deck.Land : null);
            }
            catch
            {
                _matches.Discard(match.Id);
                throw;
            }
        }
    }

    static string Text(IEnumerable<DeckEntry> main, IReadOnlyList<DeckEntry> side)
    {
        static string Lines(IEnumerable<DeckEntry> x) => string.Join("\n", x.Select(c => $"{c.Count} {c.Name}"));
        return side.Count == 0 ? Lines(main) : $"{Lines(main)}\nSideboard\n{Lines(side)}";
    }

    /// <summary>The duel the player is in the middle of, taken up again if it had been put by; or null.</summary>
    public DuelView Current(int player)
    {
        if (_store.Playing(player) is not { } ante)
            return null;
        if (Find(ante.MatchId) is { } match)
        {
            var (setup, usual) = (match.Setup, match.Setup.StartingLife);
            return new DuelView(ante.AnteId, match.Id, match.Seats[1].Name, Rivals.Of(ante.Rival)?.DeckName, ante.Yours, ante.Theirs, SideView.Of(setup.Seats[0], usual), SideView.Of(setup.Seats[1], usual), setup.House ?? []);
        }
        // Lost with the server it was played on: nobody won it.
        _store.Void(ante.AnteId);
        return null;
    }

    Match Find(string id)
    {
        try
        {
            return _matches.Get(id);
        }
        catch (HubException)
        {
            try
            {
                return _matches.Continue(id) ? _matches.Get(id) : null;
            }
            catch (HubException)
            {
                return null;
            }
        }
    }

    /// <summary>The player gets up from the table. If the duel wasn't over, it is now, and they have lost it.</summary>
    public OutcomeView Leave(int player, int id)
    {
        var ante = _store.Ante(player, id) ?? throw new RefusedException("There is no such duel.");
        if (ante is { Won: null, MatchId: { } match })
        {
            if (Find(match)?.Status() is not { } status)
                _store.Void(id);
            else if (status.Phase is "over" or "error")
                Settle(ante, status);
            else
                _store.Settle(player, id, false);
        }
        if (ante.MatchId is not null)
            _matches.Discard(ante.MatchId);
        ante = _store.Ante(player, id);
        var card = ante.Won switch { true => ante.Theirs, false => ante.Yours, _ => null };
        return new OutcomeView(ante.Won, card is null || Starters.IsFree(card) ? null : card, _game.Open(player));
    }

    void Settle(MatchStatus status)
    {
        try
        {
            if (_store.Ante(status.Id) is { Won: null } ante)
                Settle(ante, status);
        }
        catch (Exception ex)
        {
            // The match's own thread mustn't fall over this; leaving the table settles it again.
            Console.WriteLine($"The ante of match {status.Id} isn't settled: {ex.Message}");
        }
    }

    void Settle(WorldAnte ante, MatchStatus status)
    {
        if (status.Phase == "over" && status.Score[0] != status.Score[1])
            _store.Settle(ante.PlayerId, ante.AnteId, status.Score[0] > status.Score[1]);
        else
            _store.Void(ante.AnteId);
    }

    /// <summary>The server has started: the duels being played when it stopped go on. Those put by whose player has been forgotten since are thrown out. Returns how many go on.</summary>
    public int Restore()
    {
        var resumed = _matches.Restore();
        foreach (var record in _matches.Saved().Where(x => _store.Ante(x.Id) is null))
            _matches.DeleteSaved(record.Id);
        return resumed;
    }

    /// <summary>Puts by the duels nobody has been at for a while, for their players to come back to. Asked every minute.</summary>
    public void Tidy(DateTime now)
    {
        foreach (var match in _matches.All.Where(x => _matches.Presence.Abandoned(x.Id, false, x.ActiveUtc, now)).ToList())
            PutBy(match);
    }

    /// <summary>The server is stopping: what someone is at is resumed when it starts again; what nobody is at is put by.</summary>
    public void Stop()
    {
        foreach (var match in _matches.All.Where(x => !_matches.Presence.Here(x.Id)).ToList())
            PutBy(match);
        _matches.FlushAll();
    }

    void PutBy(Match match)
    {
        try
        {
            // One that is over needs no keeping, nor one whose player has been forgotten.
            if (_store.Ante(match.Id) is not { Won: null } || !_matches.SaveForLater(match.Id))
                _matches.Discard(match.Id);
        }
        catch (HubException)
        {
            // Gone meanwhile.
        }
    }
}
