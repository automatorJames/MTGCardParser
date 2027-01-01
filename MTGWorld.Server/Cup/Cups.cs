using System.Collections.Concurrent;
using MTGDuel.Server.Decks;

namespace MTGWorld.Server;

// What the screens of a tournament get and send, all under /api/world/players/{id}; what can't be done is answered with 409 and { error }.
//
//   POST cup/offer         CupEntry    CupOffer    what a town's tournament of that day is, before one signs up
//   GET  cup                           CupView     the one they are in, or have last been in and not left; 204 without one
//   POST cup               CupEntry    CupView     pays the fee and hands in the deck
//   POST cup/match                     CupView     begins the next match, or goes on with it: the duel screen joins Match, as seat 0
//   POST cup/match/leave               CupView     gets up from the table: a match that isn't over is lost
//   POST cup/keepsake      CupChoice   CupView     the winner's choice
//   POST cup/leave                     nothing     goes home, or shuts the door behind one that is over

/// <summary>Someone of the town, as the page knows them: what they are called, and the land and number they are painted by.</summary>
public sealed record CupLocal(string Name, int Region, int Variant);
public sealed record CupEntry(string Town, int Id, int Day, int Grade, IReadOnlyList<CupLocal> Locals, int? Deck = null);
public sealed record CupChoice(string Name);

/// <summary>Someone at the table. Deck is what they play, once the player has played them or it is all over.</summary>
public sealed record CupSeatView(int Seat, string Name, bool You, string Habit, int Region, int Variant, string Deck);
/// <summary>Entered: the player has been in this one. Busy: they are still in another.</summary>
public sealed record CupOffer(int Released, string Format, string Set, string SetName, int Fee, IReadOnlyList<Prize> Prizes, int Keepsakes, IReadOnlyList<CupSeatView> Field, bool Entered, bool Busy);

/// <summary>A tournament as it stands, in the words of a <see cref="DraftView"/> where it is the same. Keepsakes is there while the winner has one to choose.</summary>
public sealed record CupView(int Id, string Phase, string Town, int TownId, int Released, string Format, string Set, string Name, int Games, IReadOnlyList<CupSeatView> Table, string DeckName, IReadOnlyList<DeckEntry> Main, IReadOnlyList<DeckEntry> Side,
    IReadOnlyList<RoundView> Rounds, IReadOnlyList<StandingView> Standings, string Foe, string Match, bool CanPlay, bool OthersPlaying, int? Place, Prize Prize, int Coins, IReadOnlyList<string> Keepsakes, string Chosen);

/// <summary>The part of the player's game that is about these: the tournament they are in, if any, and whether a match of it is waiting.</summary>
public sealed record CupPart(string Phase, string Town, bool Match, bool Choosing);

/// <summary>The constructed tournaments of the card shops, as the player has to do with them. A player's calls are taken one at a time, and all is kept at every step.</summary>
public sealed class Cups
{
    readonly CupStore _store;
    readonly WorldStore _world;
    readonly Calendar _calendar;
    readonly Market _market;
    readonly Formats _formats;
    readonly CupDecks _decks;
    readonly OtherTables _others;
    readonly Tables _tables;
    readonly ConcurrentDictionary<int, Lock> _locks = new();

    public Cups(CupStore store, WorldStore world, Calendar calendar, Market market, Formats formats, CupDecks decks, QuickGames games, Tables tables)
    {
        (_store, _world, _calendar, _market, _formats, _decks, _others, _tables) = (store, world, calendar, market, formats, decks, new(games), tables);
        _tables.Over += MatchOver;
    }

    Lock Of(int player) => _locks.GetOrAdd(player, _ => new());
    WorldPlayer Need(int player) => _world.Player(player) ?? throw new RefusedException("There is no such game.");

    public CupPart Part(int player) => _store.Current(player) is { } row && Cup.Load(row.State) is var cup ? new(cup.Phase, cup.Town, cup.Playing, cup.Choosing) : null;

    // ---- Who comes, and with what ---------------------------------------------------------------------------------

    /// <summary>How many of the seven are from this very town, if there are so many.</summary>
    public const int Locals = 4;

    static int SeedOf(int seed, int town, int day) => unchecked((seed * 7919 + town * 104729 + day * 1299709 + 911) & int.MaxValue);

    /// <summary>
    /// The seven others of a day, the same each time they are asked for: people of the town, and some who are known from the drafts. In a corner shop most have
    /// a ready made deck; the better the shop, the more bring a tuned one, and the better they play it.
    /// </summary>
    public IReadOnlyList<CupSeat> Field(int seed, CupEntry at, int released)
    {
        var chance = new Random(SeedOf(seed, at.Id, at.Day));
        var grade = Math.Clamp(at.Grade, 0, 2);
        var locals = (at.Locals ?? []).Where(x => x?.Name?.Trim() is { Length: > 0 and <= 60 }).Select(x => new CupSeat { Name = x.Name.Trim(), Region = Math.Clamp(x.Region, 0, 8), Variant = Math.Clamp(x.Variant, 0, 99_999_999), Skill = Math.Min(5, 2 + chance.Next(3) + grade / 2) })
            .DistinctBy(x => x.Name).Where(x => x.Name != "You" && !Drafters.Townsfolk.Any(t => t.Name == x.Name)).Take(12).ToArray();
        var known = Drafters.Townsfolk.ToArray();
        chance.Shuffle(locals);
        chance.Shuffle(known);
        CupSeat[] seven = [.. locals.Take(Locals)];
        seven = [.. seven, .. known.Take(Bracket.Seats - 1 - seven.Length).Select(x => new CupSeat { Name = x.Name, Skill = x.Skill })];
        chance.Shuffle(seven);
        // No two bring the same one.
        CupDeck[] bring = [.. Shuffled(_decks.At(released, CupDecks.Tuned)).Take(grade switch { 0 => 2, 1 => 4, _ => 6 }), .. Shuffled(_decks.At(released, CupDecks.Theme))];
        // Whoever plays better has the better deck.
        foreach (var (who, deck) in seven.OrderByDescending(x => x.Skill).Zip(bring))
            (who.Deck, who.Main, who.Side) = (deck.Name, [.. deck.Cards], [.. deck.Beside]);
        return seven;

        CupDeck[] Shuffled(IEnumerable<CupDeck> of)
        {
            var all = of.ToArray();
            chance.Shuffle(all);
            return all;
        }
    }

    static CupSeatView Seat(CupSeat x, int n, bool deck) => new(n, n == 0 ? "You" : x.Name, n == 0, Drafters.Townsfolk.FirstOrDefault(t => t.Name == x.Name)?.Habit, x.Region, x.Variant, deck ? x.Deck : null);

    static CupEntry Clean(CupEntry at) => at with { Town = at.Town?.Trim() is { Length: > 0 } named ? named[..Math.Min(named.Length, 100)] : "Somewhere", Day = Math.Max(0, at.Day) };

    public CupOffer Offer(int player, CupEntry at)
    {
        at = Clean(at);
        var (who, released) = (Need(player), _world.Released(player));
        var set = _calendar.Sets[released];
        var entered = _world.Together(w => CupStore.Entered(w, player, at.Id, at.Day));
        return new(released, Formats.At(released).Name, set.Code, set.Name, CupPrizes.Fee(set, _market), [.. Enumerable.Range(1, Bracket.Seats).Select(p => CupPrizes.Of(p, Pack.IsSmall(set)))], CupPrizes.Keepsakes,
            [.. Field(who.Seed, at, released).Select((x, n) => Seat(x, n + 1, false))], entered, _store.Current(player) is { } row && Cup.Load(row.State).Phase != "over");
    }

    public CupView Begin(int player, CupEntry at)
    {
        lock (Of(player))
        {
            at = Clean(at);
            var (who, released) = (Need(player), _world.Released(player));
            var last = _store.Current(player);
            if (last is not null && Cup.Load(last.State) is var old && (old.Phase != "over" || old.Choosing))
                throw new RefusedException(old.Phase != "over" ? $"You are still in the tournament in {old.Town}." : "Choose your card from the last one first.");
            var deck = _world.Decks(player).FirstOrDefault(x => x.DeckId == at.Deck) ?? throw new RefusedException("Which deck?");
            var by = _world.Copies(player).Where(x => x is { Stored: false, Playable: true }).ToLookup(x => x.Name);
            if (_formats.Check(deck.Main, deck.Sideboard, released, x => by[x].Count()) is { Legal: false, Troubles: var why })
                throw new RefusedException($"{deck.Name} can\u2019t be played here: {string.Join(", ", why)}.");
            var set = _calendar.Sets[released];
            var cup = Cup.Begin(at.Town, at.Id, at.Day, released, CupPrizes.Fee(set, _market), Random.Shared.Next(), new CupSeat { Deck = deck.Name, Main = [.. deck.Main], Side = [.. deck.Sideboard] }, Field(who.Seed, at, released));
            var id = _world.Together(w =>
            {
                if (CupStore.Entered(w, player, at.Id, at.Day))
                    throw new RefusedException("You have played in today\u2019s tournament here. There is another one tomorrow.");
                if (last is not null)
                    CupStore.Update(w, last, Cup.Load(last.State), closed: true);
                w.Coins(player, -cup.Fee);
                w.Note(player, "cup", null, null, 0, -cup.Fee);
                return CupStore.Insert(w, player, cup);
            });
            PlayOthers(id, player, cup);
            return View(id, player, cup);
        }
    }

    // ---- The tournament -------------------------------------------------------------------------------------------

    /// <summary>The one the player is in, or null. Tables that were being played when a server stopped are played again.</summary>
    public CupView Current(int player)
    {
        lock (Of(player))
        {
            if (_store.Current(player) is not { } row)
                return null;
            var cup = Cup.Load(row.State);
            PlayOthers(row.CupId, player, cup);
            return View(row.CupId, player, cup);
        }
    }

    /// <summary>Changes the player's tournament and saves it, with their prize once their place is settled.</summary>
    CupView Change(int player, Action<WorldCupRow, Cup> change, bool close = false, Action<Work, Cup> also = null)
    {
        lock (Of(player))
        {
            var row = _store.Current(player) ?? throw new RefusedException("You are in no tournament.");
            var cup = Cup.Load(row.State);
            change(row, cup);
            var changed = cup.Save();
            _world.Together(w =>
            {
                // If the database has this done over, it is from here on.
                cup = Cup.Load(changed);
                if (cup is { Place: { } place, Paid: false })
                {
                    cup.Paid = true;
                    var set = _calendar.Sets[cup.Released];
                    var prize = CupPrizes.Of(place, Pack.IsSmall(set));
                    DraftStore.AddPacks(w, player, set.Code, prize.Packs, "prize");
                    if (place == 1)
                        cup.Keepsakes = [.. CupPrizes.Draw(new Random(cup.Seed), _formats, _market, cup.Released, cup.Fee)];
                    var (won, lost) = cup.Standings().Where(x => x.Seat == 0).Select(x => (x.Won, x.Lost)).Single();
                    w.Deed(player, "cup", set.Key, 1, new { town = cup.TownId, place, won, lost, deck = cup.Table[0].Deck, foe = cup.Rounds[^1].Where(x => x.Has(0)).Select(x => cup.Called(x.Other(0))).FirstOrDefault(), format = Formats.At(cup.Released).Name });
                }
                also?.Invoke(w, cup);
                CupStore.Update(w, row, cup, close);
                return true;
            });
            if (!close)
                PlayOthers(row.CupId, player, cup);
            return View(row.CupId, player, cup);
        }
    }

    /// <summary>The player's next match, or the one they were in the middle of.</summary>
    public CupView Play(int player) => Change(player, (_, cup) =>
    {
        if (cup.Mine is not { Winner: null } mine)
            throw new RefusedException(cup.Phase == "playing" ? "The others are still at it. Have a biscuit." : "There is no match to play.");
        if (cup.Match is { } last && !cup.Playing)
        {
            _tables.Leave(last);
            cup.Match = null;
        }
        var (you, foe) = (cup.Table[0], cup.Table[mine.Other(0)]);
        cup.Match = _tables.Sit(cup.Match, you.Main, you.Side, foe.Name, foe.Skill, foe.Main, foe.Side, cup.Games);
        cup.MatchRound = cup.Rounds.Count;
    });

    /// <summary>The player gets up from the table: a match that isn't over is lost, but one that the server lost or that broke down is begun again.</summary>
    public CupView GetUp(int player) => Change(player, (_, cup) =>
    {
        if (cup.Match is not { } match)
            return;
        var ((there, result), playing) = (_tables.Leave(match), cup.Playing);
        cup.Match = null;
        if (playing && there)
            cup.Settle(result ?? (false, cup.Games / 2 + 1, 0, "left"));
    });

    public CupView Choose(int player, CupChoice body) => Change(player, (_, cup) =>
    {
        if (!cup.Choosing || !cup.Keepsakes.Contains(body.Name))
            throw new RefusedException("That isn\u2019t one of the three.");
        cup.Chosen = body.Name;
    }, also: (w, cup) => w.Gain(player, new NewCopy(cup.Chosen, "cup", cup.Town, Foil: true)));

    /// <summary>The player goes home. Between their last match and the end of the others' there is nothing to lose by it.</summary>
    public void Leave(int player) => Change(player, (_, cup) =>
    {
        if (cup.Choosing)
            throw new RefusedException("Choose your card first.");
        if (cup.Match is { } match)
            _tables.Leave(match);
        cup.Match = null;
        if (cup.Phase != "over")
            cup.Leave();
    }, close: true);

    /// <summary>A match of the duel server's has been decided, on its own thread. The screen may still be looking at it, so it stays until they get up.</summary>
    void MatchOver(string match, (bool Won, int For, int Against, string How) result)
    {
        if (_store.PlayerOf(match) is not { } player)
            return;
        Change(player, (_, cup) =>
        {
            if (cup.Match == match && cup.Playing)
                cup.Settle(result);
        });
    }

    void PlayOthers(int id, int player, Cup cup) => _others.Play(id, cup, seat => cup.Table[seat].Main, (round, at, winner, result) => Change(player, (row, now) =>
    {
        if (row.CupId == id && now.Rounds.Count == round + 1 && now.Phase == "playing")
            now.Settle(now.Rounds[round][at], winner, result.Won, result.Lost, result.How);
    }));

    CupView View(int id, int player, Cup cup)
    {
        var (set, mine, you) = (_calendar.Sets[cup.Released], cup.Mine, cup.Table[0]);
        bool Met(int seat) => cup.Phase == "over" || cup.Rounds.Any(r => r.Any(t => t.Has(0) && t.Has(seat) && t.Winner is not null));
        return new(id, cup.Phase, cup.Town, cup.TownId, cup.Released, Formats.At(cup.Released).Name, set.Code, set.Name, cup.Games, [.. cup.Table.Select((x, n) => Seat(x, n, n == 0 || Met(n)))], you.Deck, you.Main, you.Side,
            cup.RoundViews(), cup.StandingViews(), mine is null ? null : cup.Called(mine.Other(0)), cup.Playing ? cup.Match : null, mine is { Winner: null }, mine is { Winner: not null },
            cup.Place, cup.Place is { } place ? CupPrizes.Of(place, Pack.IsSmall(set)) : null, Need(player).Coins, cup.Choosing ? cup.Keepsakes : null, cup.Chosen);
    }
}
