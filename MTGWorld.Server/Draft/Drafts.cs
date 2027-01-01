using System.Collections.Concurrent;
using MTGDuel.Server.Decks;

namespace MTGWorld.Server;

/// <summary>
/// Packs and drafts, as the player has to do with them: buying and opening, signing up, picking, handing in a deck, and
/// the tournament, whose own matches are at <see cref="Tables"/>. A player's calls are taken one at a time.
/// </summary>
public sealed class Drafts
{
    readonly DraftStore _store;
    readonly WorldStore _world;
    readonly Calendar _calendar;
    readonly Market _market;
    readonly Ratings _ratings;
    readonly OtherTables _others;
    readonly Tables _tables;
    readonly ConcurrentDictionary<int, Lock> _locks = new();

    public Drafts(DraftStore store, WorldStore world, Calendar calendar, Market market, Ratings ratings, QuickGames games, Tables tables)
    {
        (_store, _world, _calendar, _market, _ratings, _others, _tables) = (store, world, calendar, market, ratings, new(games), tables);
        _tables.Over += MatchOver;
    }

    /// <summary>Games of a draft have been written down: the files they can be played again from.</summary>
    public event Action<IReadOnlyList<string>> Played;

    /// <summary>What a draft is at that is begun from the menu.</summary>
    public const string AtHome = "the kitchen table";

    Lock Of(int player) => _locks.GetOrAdd(player, _ => new());

    int Coins(int player) => (_world.Player(player) ?? throw new RefusedException("There is no such game.")).Coins;

    static void Pay(Work w, int player, int coins, string kind)
    {
        if (coins == 0)
            return;
        w.Coins(player, -coins);
        w.Note(player, kind, null, null, 0, -coins);
    }

    static void Give(Work w, int player, IEnumerable<PackCard> cards, string how, string from)
    {
        foreach (var x in cards)
            w.Gain(player, new NewCopy(x.Name, how, from, x.Set, x.Foil));
    }

    // ---- Packs ------------------------------------------------------------------------------------------------

    CardSet Released(int player, string code) =>
        _calendar.Set(code) is { } set && set.Index <= _world.Released(player) ? set : throw new RefusedException("Nobody here has heard of that set. Not yet, anyway.");

    public PacksView Packs(int player) => new(Coins(player),
        [.. _calendar.Out(_world.Released(player)).Reverse().Select(x => new PackOffer(x.Code, x.Name, x.Released.ToString("yyyy-MM-dd"), Pack.Price(x, _market), x.Size, Pack.LoosePrice(x, _market), Pack.Loose.Count))],
        [.. _store.Packs(player).GroupBy(x => x.SetCode).Select(x => (Set: _calendar.Set(x.Key), Rows: x)).Where(x => x.Set is not null).OrderByDescending(x => x.Set.Index)
            .Select(x => new SealedView(x.Rows.First().PackId, x.Set.Code, x.Set.Name, x.Rows.Count()))]);

    public PacksView Buy(int player, BuyPack body)
    {
        var set = Released(player, body.Set);
        var price = Pack.Price(set, _market);
        if (body.Price != price)
            throw new RefusedException("The price has changed. Have another look.");
        _world.Together(w =>
        {
            Pay(w, player, price, "pack");
            DraftStore.AddPacks(w, player, set.Code, 1, "bought");
            return true;
        });
        return Packs(player);
    }

    public OpenedView Open(int player, int pack)
    {
        var had = _world.Copies(player).Select(x => x.Name).ToHashSet();
        var (set, cards) = _world.Together(w =>
        {
            var set = _calendar.Set(DraftStore.OpenPack(w, player, pack)) ?? throw new RefusedException("That pack is open already.");
            var cards = Pack.Open(set, Random.Shared);
            Give(w, player, cards, "pack", set.Name);
            w.Deed(player, "opened", set.Key, 1, new { foils = cards.Count(x => x.Foil), rares = cards.Count(x => x.Rarity == 2) });
            return (set, cards);
        });
        return Shown(player, set, cards, had);
    }

    /// <summary>A few loose cards, out of a pack that somebody else has been at. They're turned over like the rest.</summary>
    public OpenedView Loose(int player, BuyPack body)
    {
        var set = Released(player, body.Set);
        var price = Pack.LoosePrice(set, _market);
        if (body.Price != price)
            throw new RefusedException("The price has changed. Have another look.");
        var had = _world.Copies(player).Select(x => x.Name).ToHashSet();
        var cards = Pack.Open(set, Pack.Loose, Random.Shared);
        _world.Together(w =>
        {
            Pay(w, player, price, "loose");
            Give(w, player, cards, "loose", set.Name);
            return true;
        });
        return Shown(player, set, cards, had);
    }

    OpenedView Shown(int player, CardSet set, IReadOnlyList<PackCard> cards, HashSet<string> had) => new(set.Code, set.Name, cards, cards.Sum(x => Draft.Worth(x, _market)), [.. cards.Select(x => x.Name).Where(x => !had.Contains(x) && !Starters.IsFree(x))], Packs(player));

    /// <summary>What the client is told with everything else the player has.</summary>
    public DraftsPart Part(int player)
    {
        var draft = _store.Current(player) is { } row ? Draft.Load(row.State) : null;
        return new DraftsPart(_store.Packs(player).Count, draft?.Phase, draft?.Set, draft?.Town, draft is { Playing: true }, draft is { Choosing: true });
    }

    // ---- The draft --------------------------------------------------------------------------------------------

    static IReadOnlyList<Prize> Prizes(Func<int, Prize> at) => [.. Enumerable.Range(1, Draft.Seats).Select(at)];

    public IReadOnlyList<OfferView> Offers(int player) => [.. _calendar.Out(_world.Released(player)).Reverse().Select(x =>
    {
        var mix = Mix.Of(x, _calendar);
        var (fee, lent) = (mix.Fee(_market), mix.LentFee(_market));
        return new OfferView(x.Code, x.Name, fee, mix.Names, mix.AtOnce, mix.Cards, [.. Prize.Splits.Select(s => new SplitOffer(s, Prizes(p => Prize.Of(s, p, Pack.IsSmall(x)))))], new LentOffer(lent, Draft.Keeps, Prizes(p => Prize.Lent(p, lent))), x.Released.Year);
    })];

    /// <summary>The draft the player is in, or null. One whose other tables were being played when a server stopped has them played again.</summary>
    public DraftView Current(int player)
    {
        lock (Of(player))
        {
            if (_store.Current(player) is not { } row)
                return null;
            var draft = Draft.Load(row.State);
            PlayOthers(row.DraftId, player, draft);
            return View(row.DraftId, player, draft);
        }
    }

    public DraftView Begin(int player, SignUp body)
    {
        lock (Of(player))
        {
            var set = Released(player, body.Set);
            var last = _store.Current(player);
            if (last is not null && Draft.Load(last.State).Phase != "over")
                throw new RefusedException("You are in a draft already.");
            if (last is not null && Draft.Load(last.State).Choosing)
                throw new RefusedException("Choose the cards you keep from the last one first.");
            var mix = Mix.Of(set, _calendar);
            var practice = _world.Player(player).Practice;
            var town = practice ? AtHome : body.Town?.Trim() is { Length: > 0 } named ? named[..Math.Min(named.Length, 100)] : "Somewhere";
            var draft = Draft.Begin(mix, town, body.Games >= 3 ? 3 : 1, Random.Shared.Next());
            draft.Practice = practice;
            draft.Lent = body.Lent && !practice;
            draft.Split = body.Lent || practice ? null : body.Split ?? Prize.Splits[^1];
            if (draft.Split is { } split && !Prize.Splits.Contains(split))
                throw new RefusedException("Nobody shares out the prizes like that.");
            draft.Fee = practice ? 0 : body.Lent ? mix.LentFee(_market) : mix.Fee(_market);
            // As though all of it had been handed over already: there is nothing to hand over.
            if (practice)
                (draft.Given, draft.Paid) = (true, true);
            var id = _world.Together(w =>
            {
                if (last is not null)
                    DraftStore.Update(w, last, Draft.Load(last.State), closed: true);
                Pay(w, player, draft.Fee, "draft");
                return DraftStore.Insert(w, player, draft);
            });
            return View(id, player, draft);
        }
    }

    /// <summary>Changes the player's draft and saves it, with whatever they get by it: their cards once their first match is played, their prize when their place is settled.</summary>
    DraftView Change(int player, Action<WorldDraftRow, Draft> change, bool close = false, Action<Work, Draft> also = null)
    {
        lock (Of(player))
        {
            var row = _store.Current(player) ?? throw new RefusedException("You are in no draft.");
            var draft = Draft.Load(row.State);
            draft.Given ??= draft.Phase != "picking";
            change(row, draft);
            var changed = draft.Save();
            _world.Together(w =>
            {
                // If the database has this done over, it is from here on.
                draft = Draft.Load(changed);
                if (!draft.Lent && draft.Given == false && (draft.Played || draft.Phase == "over"))
                {
                    draft.Given = true;
                    Give(w, player, draft.Earned, "drafted", draft.Town);
                }
                if (draft is { Place: { } place, Paid: false })
                {
                    draft.Paid = true;
                    var prize = draft.PrizeFor(place);
                    Pay(w, player, -prize.Coins, "prize");
                    DraftStore.AddPacks(w, player, draft.Set, prize.Packs, "prize");
                    var (won, lost) = draft.Standings().Where(x => x.Seat == 0).Select(x => (x.Won, x.Lost)).Single();
                    w.Deed(player, "draft", _calendar.Set(draft.Set).Key, 1, new { town = draft.Town, place, won, lost, lent = draft.Lent });
                }
                also?.Invoke(w, draft);
                DraftStore.Update(w, row, draft, close && !draft.Choosing);
                return true;
            });
            if (!close)
                PlayOthers(row.DraftId, player, draft);
            return View(row.DraftId, player, draft);
        }
    }

    public DraftView Take(int player, PickBody body) => Change(player, (_, draft) =>
    {
        if (draft.Phase == "picking" && (draft.Round + 1, draft.Pick + 1) != (body.Round, body.Pick))
            throw new RefusedException("That pack has been passed on already.");
        draft.Take(body.Name, _ratings);
    });

    public DraftView LayAside(int player, AsideBody body) => Change(player, (_, draft) => draft.LayAside(body.Cards));

    /// <param name="main">Only of the cards that aren't laid aside.</param>
    public DraftDeck Suggest(int player, bool main = false)
    {
        var draft = _store.Current(player) is { } row ? Draft.Load(row.State) : throw new RefusedException("You are in no draft.");
        if (draft.Phase == "picking")
            throw new RefusedException("You haven\u2019t finished picking cards yet.");
        return new DraftDeck(Drafters.Build([.. draft.Table[0].Pool.Where((_, i) => !main || !draft.Aside.Contains(i)).Select(x => x.Name)], _ratings));
    }

    public DraftView Submit(int player, DraftDeck body) => Change(player, (_, draft) =>
    {
        if (draft.Phase is not ("building" or "playing"))
            throw new RefusedException(draft.Phase == "picking" ? "Pick first, build later." : "The tournament is over.");
        if (draft.Playing)
            throw new RefusedException("Finish the match with the deck you began it with.");
        draft.Start(body.Main);
    });

    /// <summary>The player's next match, or the one they were in the middle of.</summary>
    public DraftView Play(int player) => Change(player, (_, draft) =>
    {
        if (draft.Phase == "building")
            throw new RefusedException("They are waiting for your deck.");
        if (draft.Mine is not { Winner: null } mine)
            throw new RefusedException(draft.Phase == "playing" ? "The others are still at it. Have a biscuit." : "There is no match to play.");
        if (draft.Match is { } last && !draft.Playing)
        {
            _tables.Leave(last);
            draft.Match = null;
        }
        var foe = draft.Table[mine.Other(0)];
        draft.Match = _tables.Sit(draft.Match, draft.Table[0].Deck, draft.Side(), foe, draft.Games);
        draft.MatchRound = draft.Rounds.Count;
    });

    /// <summary>The player gets up from the table: a match that isn't over is lost, but one that the server lost or that broke down is begun again.</summary>
    public DraftView GetUp(int player)
    {
        Record record = null;
        var view = Change(player, (row, draft) =>
        {
            if (draft.Match is not { } match)
                return;
            record = Noted(row, draft, match, true);
            var ((there, result), playing) = (_tables.Leave(match), draft.Playing);
            draft.Match = null;
            if (playing && there)
                draft.Settle(result ?? (false, draft.Games / 2 + 1, 0, "left"));
        }, also: (w, _) => Write(w, record));
        Tell(record);
        return view;
    }

    /// <summary>The games of a match, to be written down.</summary>
    sealed record Record(int Draft, int Round, string Match, string Foe, IReadOnlyList<MTGDuel.Server.Play.GameResult> Games);

    /// <param name="leaving">Whether the player is getting up, so that the game they are in the middle of is over.</param>
    Record Noted(WorldDraftRow row, Draft draft, string match, bool leaving) => draft.Rounds.ElementAtOrDefault(draft.MatchRound - 1)?.Single(x => x.Has(0)) is { } table
        ? new(row.DraftId, draft.MatchRound, match, draft.Table[table.Other(0)].Name, _tables.Games(match, leaving && draft.Playing)) : null;

    static void Write(Work w, Record record)
    {
        if (record is not null)
            DraftStore.AddGames(w, record.Draft, record.Round, record.Match, record.Foe, record.Games);
    }

    void Tell(Record record)
    {
        if (record is { Games.Count: > 0 })
            Played?.Invoke([.. record.Games.Select(x => Path.GetFileName(x.LogPath))]);
    }

    /// <summary>Of a draft with lent cards, those the player takes home; the shop has the others back.</summary>
    public DraftView Keep(int player, KeepBody body) => Change(player, (_, _) => { }, also: (w, draft) =>
    {
        Pay(w, player, draft.Owed(body.Cards, _market), "kept");
        Give(w, player, body.Cards.Select(x => draft.Table[0].Pool[x]), "kept", draft.Town);
        draft.Kept = true;
    });

    /// <summary>The player goes home, though not without choosing their cards if they were lent and there has been a tournament. Between their last match and the end of the others' there is nothing to lose by it.</summary>
    public void Leave(int player)
    {
        Record record = null;
        Change(player, (row, draft) =>
        {
            if (draft.Choosing)
                throw new RefusedException("Choose the cards you keep first.");
            if (draft.Match is { } match)
            {
                record = Noted(row, draft, match, true);
                _tables.Leave(match);
            }
            draft.Match = null;
            if (draft.Phase != "over")
                draft.Leave();
        }, close: true, also: (w, _) => Write(w, record));
        Tell(record);
    }

    // ---- The tables -------------------------------------------------------------------------------------------

    /// <summary>A match of the duel server's has been decided, on its own thread. The screen may still be looking at it, so it stays until they get up.</summary>
    void MatchOver(string match, (bool Won, int For, int Against, string How) result)
    {
        if (_store.PlayerOf(match) is not { } player)
            return;
        Record record = null;
        Change(player, (row, draft) =>
        {
            if (draft.Match != match)
                return;
            record = Noted(row, draft, match, false);
            if (draft.Playing)
                draft.Settle(result);
        }, also: (w, _) => Write(w, record));
        Tell(record);
    }

    /// <summary>Has the tables of this round played that nobody is at yet.</summary>
    void PlayOthers(int id, int player, Draft draft) => _others.Play(id, draft, seat => draft.Table[seat].Deck, (round, at, winner, result) => Change(player, (row, now) =>
    {
        if (row.DraftId == id && now.Rounds.Count == round + 1 && now.Phase == "playing")
            now.Settle(now.Rounds[round][at], winner, result.Won, result.Lost, result.How);
    }));

    // ---- What is shown ----------------------------------------------------------------------------------------

    DraftView View(int id, int player, Draft draft)
    {
        var mix = Mix.Of(_calendar.Set(draft.Set), _calendar);
        var mine = draft.Mine;
        return new DraftView(id, draft.Phase, draft.Town, draft.Set, mix.Set.Name, draft.Games, mix.Names, mix.AtOnce,
            draft.Round + 1, draft.Pick + 1, draft.Left,
            draft.Phase == "picking" ? [.. draft.Hands[0].OrderByDescending(x => x.Rarity).ThenBy(x => Starters.IsFree(x.Name))] : [], draft.Table[0].Pool,
            [.. draft.Table.Select((x, i) => new DrafterView(i, draft.Called(i), i == 0, i == 0 ? null : x.Who.Habit, x.Pool.Count, x.Mood))],
            draft.Table[0].Deck,
            draft.RoundViews(), draft.StandingViews(),
            mine is null ? null : draft.Called(mine.Other(0)), draft.Playing ? draft.Match : null, mine is { Winner: null }, mine is { Winner: not null },
            draft.Place, draft.Place is { } place && !draft.Practice ? draft.PrizeFor(place) : null, Coins(player),
            draft.Lent, draft.Choosing ? new KeepView(Draft.Keeps, draft.PrizeFor(draft.Place.Value).Free, [.. draft.Table[0].Pool.Select(x => Draft.Worth(x, _market))]) : null, draft.Aside, draft.Practice);
    }
}
