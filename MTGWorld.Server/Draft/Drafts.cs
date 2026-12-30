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
    readonly QuickGames _games;
    readonly Tables _tables;
    readonly ConcurrentDictionary<int, Lock> _locks = new();
    // The tables somebody is playing at, or waiting for a thread to: draft, round and place in it.
    readonly ConcurrentDictionary<(int Draft, int Round, int Table), bool> _playing = new();

    public Drafts(DraftStore store, WorldStore world, Calendar calendar, Market market, Ratings ratings, QuickGames games, Tables tables)
    {
        (_store, _world, _calendar, _market, _ratings, _games, _tables) = (store, world, calendar, market, ratings, games, tables);
        _tables.Over += MatchOver;
    }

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
        [.. _calendar.Out(_world.Released(player)).Reverse().Select(x => new PackOffer(x.Code, x.Name, x.Released.ToString("yyyy-MM-dd"), Pack.Price(x, _market), Pack.RecipeOf(x).Count, Pack.LoosePrice(x, _market), Pack.Loose.Count))],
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
            var cards = Pack.Open(set, Random.Shared, _market);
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
        var cards = Pack.Open([(set, Pack.Loose)], Random.Shared, _market);
        _world.Together(w =>
        {
            Pay(w, player, price, "loose");
            Give(w, player, cards, "loose", set.Name);
            return true;
        });
        return Shown(player, set, cards, had);
    }

    OpenedView Shown(int player, CardSet set, IReadOnlyList<PackCard> cards, HashSet<string> had) => new(set.Code, set.Name, cards, cards.Sum(x => Draft.Worth(x, _market)), [.. cards.Select(x => x.Name).Where(x => !had.Contains(x))], Packs(player));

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
        return new OfferView(x.Code, x.Name, fee, mix.Names, [.. Prize.Splits.Select(s => new SplitOffer(s, Prizes(p => Prize.Of(s, p, Pack.IsSmall(x)))))], new LentOffer(lent, Draft.Keeps, Prizes(p => Prize.Lent(p, lent))));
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
            var town = body.Town?.Trim() is { Length: > 0 } named ? named[..Math.Min(named.Length, 100)] : "Somewhere";
            var draft = Draft.Begin(mix, town, body.Games >= 3 ? 3 : 1, Random.Shared.Next(), _market);
            draft.Lent = body.Lent;
            draft.Split = body.Lent ? null : body.Split ?? Prize.Splits[^1];
            if (draft.Split is { } split && !Prize.Splits.Contains(split))
                throw new RefusedException("Nobody shares out the prizes like that.");
            draft.Fee = body.Lent ? mix.LentFee(_market) : mix.Fee(_market);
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
    public DraftView GetUp(int player) => Change(player, (_, draft) =>
    {
        if (draft.Match is not { } match)
            return;
        var ((there, result), playing) = (_tables.Leave(match), draft.Playing);
        draft.Match = null;
        if (playing && there)
            Settle(draft, result ?? (false, draft.Games / 2 + 1, 0, "left"));
    });

    /// <summary>Of a draft with lent cards, those the player takes home; the shop has the others back.</summary>
    public DraftView Keep(int player, KeepBody body) => Change(player, (_, _) => { }, also: (w, draft) =>
    {
        Pay(w, player, draft.Owed(body.Cards, _market), "kept");
        Give(w, player, body.Cards.Select(x => draft.Table[0].Pool[x]), "kept", draft.Town);
        draft.Kept = true;
    });

    /// <summary>The player goes home, though not without choosing their cards if they were lent and there has been a tournament. Between their last match and the end of the others' there is nothing to lose by it.</summary>
    public void Leave(int player) => Change(player, (_, draft) =>
    {
        if (draft.Choosing)
            throw new RefusedException("Choose the cards you keep first.");
        if (draft.Match is { } match)
            _tables.Leave(match);
        draft.Match = null;
        if (draft.Phase != "over")
            draft.Leave();
    }, close: true);

    // ---- The tables -------------------------------------------------------------------------------------------

    static void Settle(Draft draft, (bool Won, int For, int Against, string How) result)
    {
        var mine = draft.Mine;
        draft.Settle(mine, result.Won ? 0 : mine.Other(0), result.For, result.Against, result.How);
    }

    /// <summary>A match of the duel server's has been decided, on its own thread. The screen may still be looking at it, so it stays until they get up.</summary>
    void MatchOver(string match, (bool Won, int For, int Against, string How) result)
    {
        if (_store.PlayerOf(match) is not { } player)
            return;
        Change(player, (_, draft) =>
        {
            if (draft.Match == match && draft.Playing)
                Settle(draft, result);
        });
    }

    /// <summary>Has the tables of this round played that nobody is at yet.</summary>
    void PlayOthers(int id, int player, Draft draft)
    {
        if (draft.Now is not { } round)
            return;
        var number = draft.Rounds.Count - 1;
        for (var n = 0; n < round.Count; n++)
        {
            var (at, table) = (n, round[n]);
            var key = (id, number, at);
            if (table.Has(0) || table.Winner is not null || !_playing.TryAdd(key, true))
                continue;
            var (a, b) = (draft.Table[table.A].Deck, draft.Table[table.B].Deck);
            _games.Post(() =>
            {
                try
                {
                    var (winner, won, lost, how) = _games.Play(a, b, draft.Games, game => draft.SeedOf(number, at, game));
                    Change(player, (row, now) =>
                    {
                        if (row.DraftId == id && now.Rounds.Count == number + 1 && now.Phase == "playing")
                            now.Settle(now.Rounds[number][at], winner == 0 ? table.A : table.B, won, lost, how);
                    });
                }
                catch (RefusedException)
                {
                    // The draft was left, or its player forgotten, meanwhile.
                }
                finally
                {
                    _playing.TryRemove(key, out _);
                }
            });
        }
    }

    // ---- What is shown ----------------------------------------------------------------------------------------

    DraftView View(int id, int player, Draft draft)
    {
        var mix = Mix.Of(_calendar.Set(draft.Set), _calendar);
        string Name(int seat) => seat == 0 ? "You" : draft.Table[seat].Name;
        var mine = draft.Mine;
        return new DraftView(id, draft.Phase, draft.Town, draft.Set, mix.Set.Name, draft.Games, mix.Names,
            draft.Round + 1, draft.Pick + 1, draft.Left,
            draft.Phase == "picking" ? [.. draft.Hands[0].OrderByDescending(x => x.Rarity)] : [], draft.Table[0].Pool,
            [.. draft.Table.Select((x, i) => new DrafterView(i, Name(i), i == 0, i == 0 ? null : x.Who.Habit, x.Pool.Count, x.Mood))],
            draft.Table[0].Deck,
            [.. draft.Rounds.Select((x, i) => new RoundView(i + 1, [.. x.Select(t => new PairingView(t.A, t.B, Name(t.A), Name(t.B), t.Wins[0], t.Wins[1], t.Winner, t.How, Stake(t)))]))],
            draft.Rounds.Count == 0 ? [] : [.. draft.Standings().Select(x => new StandingView(x.Seat, Name(x.Seat), x.Seat == 0, x.Won, x.Lost, x.Best, x.Worst))],
            mine is null ? null : Name(mine.Other(0)), draft.Playing ? draft.Match : null, mine is { Winner: null }, mine is { Winner: not null },
            draft.Place, draft.Place is { } place ? draft.PrizeFor(place) : null, Coins(player),
            draft.Lent, draft.Choosing ? new KeepView(Draft.Keeps, draft.PrizeFor(draft.Place.Value).Free, [.. draft.Table[0].Pool.Select(x => Draft.Worth(x, _market))]) : null, draft.Aside);
    }

    static string Stake(DraftTable x) => (x.Best, x.Of) switch
    {
        (_, 8) => "First round", (1, 4) => "Semifinal", (5, 4) => "For fifth to eighth", (1, 2) => "The final",
        (3, 2) => "For third", (5, 2) => "For fifth", _ => "For not coming last",
    };
}
