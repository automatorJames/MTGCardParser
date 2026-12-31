using Microsoft.AspNetCore.SignalR;
using MTGDuel.Server.Cards;
using MTGDuel.Server.Hubs;
using MTGDuel.Server.Views;

namespace MTGWorld.Server;

// Under /api/world/players/{id}/books:
//
//   GET  album              AlbumView   the sets that are out, card by card in the collector's order, and the prizes
//   POST prize   PrizeBody  PrizeView   fetches a prize, once, if it has been earned
//   POST press   PressBody  PressView   eight copies of a card for a foil, if there are any
//   GET  guide              GuideView   the duels, the decks as far as they have been seen, the coins and the counts

/// <summary>What the player is told with everything else: the keys of the prizes they have had, and how much they have of each set that is out.</summary>
public sealed record BooksPart(IReadOnlyList<string> Prizes, IReadOnlyList<SetTally> Sets);

/// <summary>A prize as the album promises it: <see cref="Card"/> is the name of a card, or "uncommon" or "rare" for any one of those.</summary>
public sealed record PromiseView(string Key, int Coins, int Packs, string Card);

/// <summary>A set's part of the album. <see cref="Also"/> are the codes of other sets that count as it.</summary>
public sealed record AlbumSet(string Key, string Name, string Code, IReadOnlyList<string> Also, string Released, IReadOnlyList<Pocket> Cards, IReadOnlyList<PromiseView> Prizes);

/// <summary><see cref="More"/> is how many sets are yet to come out, and <see cref="Press"/> how many copies are pressed into one, 0 if they can't be.</summary>
public sealed record AlbumView(IReadOnlyList<AlbumSet> Sets, int More, IReadOnlyList<Round> Rounds, int Press);

public sealed record PressBody(string Name, string Set);
public sealed record PressView(string Name, int Copy, PlayerView Player);

public sealed record PrizeBody(string Key);

/// <summary>A prize that has just been handed over; <see cref="Copy"/> is which copy of <see cref="Card"/>.</summary>
public sealed record PrizeView(string Key, int Coins, int Packs, string Set, string Card, int? Copy, MTGWorld.Server.PlayerView Player);

/// <summary>One duel: with whose deck, what they were called, how strong they were (0 where that isn't known), whether it was won (null for a draw), after how many turns, and what changed hands.</summary>
public sealed record DuelRow(string Creature, string Foe, int Strength, bool? Won, int? Turns, string Deck, string Place, string Card, DateTime At);

/// <summary>A deck as far as it has been seen: its name, how many different cards it has, and those the player has seen, with the most copies at once.</summary>
public sealed record SeenDeck(string Creature, string Name, int Of, IReadOnlyList<SeenCard> Cards);
public sealed record SeenCard(string Name, int Count);

/// <summary>Coins that came and went for one kind of reason, as the book of trades calls it.</summary>
public sealed record Purse(string Kind, int Came, int Went);
public sealed record CountOf(string Kind, int Times);
public sealed record DraftRow(string Set, int Place);

/// <summary>What a collector is proud of: by which ways cards came, and how many; how many of them were foils; the packs opened; the drafts sat down to, played out or not; and the cards that went over a counter.</summary>
public sealed record Hoard(IReadOnlyList<CountOf> Came, int Foils, int Packs, int Drafts, int Sold);

public sealed record GuideView(DateTime Began, IReadOnlyList<DuelRow> Duels, IReadOnlyList<SeenDeck> Decks, IReadOnlyList<Purse> Coins, IReadOnlyList<CountOf> Counts, IReadOnlyList<DraftRow> Drafts, IReadOnlyList<DraftRow> Cups, Hoard Hoard);

/// <summary>The player's book: the album with its prizes, what is known of the creatures' decks, and what the records are made from.</summary>
public sealed class BooksModule(WorldStore store, WorldGame game, Calendar calendar, CardPool pool, Market market, MatchRegistry matches) : IWorldModule
{
    readonly Album _album = new(calendar, pool, market);

    public string Key => "books";

    public string Tables => """
        if object_id('WorldPrize') is null create table WorldPrize (
            PlayerId int not null constraint FK_WorldPrize_Player references WorldPlayer on delete cascade, [Key] varchar(48) not null, At datetime2 not null,
            constraint PK_WorldPrize primary key (PlayerId, [Key]));
        if object_id('WorldSeen') is null create table WorldSeen (
            PlayerId int not null constraint FK_WorldSeen_Player references WorldPlayer on delete cascade, Creature nvarchar(100) not null, Card nvarchar(256) not null,
            Count int not null, At datetime2 not null, constraint PK_WorldSeen primary key (PlayerId, Creature, Card));
        """;

    public void Map(RouteGroupBuilder world)
    {
        var books = world.MapGroup("/players/{id:int}/books");
        books.MapGet("/album", (int id) => Album(id));
        books.MapPost("/prize", (int id, PrizeBody body) => Fetch(id, body.Key));
        books.MapPost("/press", (int id, PressBody body) => Press(id, body));
        books.MapGet("/guide", (int id) => Guide(id));
    }

    public object View(int player) => store.Together(w => new BooksPart(w.Query<string>("select [Key] from WorldPrize where PlayerId = @player order by At", new { player }), Collected.Of(w, player, calendar)));

    public AlbumView Album(int player)
    {
        var sets = calendar.Out(store.Released(player));
        return new([.. sets.Select(x => new AlbumSet(x.Key, x.Name, x.Code, x.Also, x.Released.ToString("yyyy-MM-dd"), _album.Of(x), [.. _album.Rewards(x).Select(Promise)]))], calendar.Sets.Count - sets.Count, MTGWorld.Server.Album.Rounds, Condition.Foils ? MTGWorld.Server.Album.Press : 0);
    }

    static PromiseView Promise(Reward x) => new(x.Key, x.Coins, x.Packs, x.Gives switch { null => null, [var one] => one, _ => x.Key.StartsWith("rares") ? "rare" : "uncommon" });

    /// <summary>Hands over a prize, once, if every card it is for is there now, from its own set and real.</summary>
    public PrizeView Fetch(int player, string key)
    {
        string card = null;
        int? copy = null;
        Reward prize = null;
        store.Together(w =>
        {
            prize = _album.Find(key, w.Released(player)) ?? throw new RefusedException("There is no such prize.");
            var (copies, round) = (w.Copies(player), MTGWorld.Server.Album.RoundOf(key));
            if (round is not null && w.Scalar<int>("select count(*) from WorldPrize where PlayerId = @player and [Key] = @first", new { player, first = MTGWorld.Server.Album.First(key) }) == 0)
                throw new RefusedException("Take the first prize for this page before you fill it a second time.");
            var missing = prize.Needs.Except(_album.Has(prize.Set, copies.Where(x => !x.Fake), round)).Count();
            if (missing > 0 && !prize.Needs.Except(_album.Has(prize.Set, copies, round)).Any())
                throw new RefusedException("One of these cards is a fake, so there is no prize for them. Look at each closely.");
            if (missing > 0)
                throw new RefusedException(missing == 1 ? "One card is still missing." : $"{missing} cards are still missing.");
            if (w.Execute("insert WorldPrize (PlayerId, [Key], At) select @player, @key, sysutcdatetime() where not exists (select 1 from WorldPrize with (updlock, holdlock) where PlayerId = @player and [Key] = @key)", new { player, key }) == 0)
                throw new RefusedException("You have had that prize.");
            if (prize.Coins > 0)
            {
                w.Coins(player, prize.Coins);
                w.Note(player, "prize", null, null, 0, prize.Coins);
            }
            DraftStore.AddPacks(w, player, prize.Set.Code, prize.Packs, "prize");
            if (prize.Gives is { Count: > 0 } some)
            {
                card = some[Random.Shared.Next(some.Count)];
                copy = w.Gain(player, new NewCopy(card, "prize", $"the album, for {prize.Set.Name}", prize.Set.Code, Foil: true));
            }
            w.Deed(player, "prize", key, 1, new { coins = prize.Coins, packs = prize.Packs, card });
        });
        return new(key, prize.Coins, prize.Packs, prize.Set.Name, card, copy, game.Now(player));
    }

    /// <summary>
    /// Presses eight copies of a card out of one set into a foil: the most worn first, none that is one already or was left in the
    /// shop, and none the carried deck can't spare.
    /// </summary>
    public PressView Press(int player, PressBody body)
    {
        const int Of = MTGWorld.Server.Album.Press;
        if (!Condition.Foils)
            throw new RefusedException("Nothing comes of pressing cards but flat cards.");
        var copy = store.Together(w =>
        {
            var set = calendar.Set(body.Set) ?? throw new RefusedException("There is no such pocket.");
            var there = w.Copies(player, body.Name ?? "").Where(x => !x.Stored).ToList();
            var those = there.Where(x => !x.Foil && calendar.IndexOf(x.Set) == set.Index).OrderBy(x => x.Sleeve > 0).ThenByDescending(x => x.Wear).ThenBy(x => x.Id).ToList();
            if (those.Count(x => !x.Fake) < Of)
                throw new RefusedException(those.Count < Of ? $"It takes {Of} of them, all from {set.Name}." : "One of them won\u2019t lie flat with the others. Something about it isn\u2019t right.");
            var needed = w.Scalar<int>("select isnull(sum(c.Count), 0) from WorldDeckCard c join WorldPlayer p on p.DeckId = c.DeckId where p.PlayerId = @player and c.Name = @Name", new { player, body.Name });
            if (there.Count - Of + 1 < needed)
                throw new RefusedException($"Your deck needs {body.Name}. Take it out of the deck first.");
            foreach (var x in those.Where(x => !x.Fake).Take(Of))
                w.Take(player, x.Id, "pressed");
            var one = w.Gain(player, new NewCopy(there[0].Name, "pressed", null, set.Code, Foil: true));
            w.Deed(player, "pressed", there[0].Name, Of, new { set = set.Code, copy = one });
            return one;
        });
        return new(body.Name, copy, game.Now(player));
    }

    public GuideView Guide(int player) => store.Together(w =>
    {
        var duels = w.Query<DuelRow>("""
            select Subject Creature, json_value(Detail, '$.foe') Foe, isnull(convert(int, json_value(Detail, '$.strength')), 0) Strength, convert(bit, json_value(Detail, '$.won')) Won, convert(int, json_value(Detail, '$.turns')) Turns,
                json_value(Detail, '$.deckName') Deck, json_value(Detail, '$.place') Place, json_value(Detail, '$.card') Card, At
            from WorldDeed where PlayerId = @player and Kind = 'duel' order by DeedId
            """, new { player });
        // Whatever they once laid down as their ante has been seen as well.
        var seen = w.Query<(string Creature, string Card, int Count)>("""
            select Creature, Card, max(Count) Count from (
                select Creature, Card, Count from WorldSeen where PlayerId = @player
                union all select Rival, Theirs, 1 from WorldAnte where PlayerId = @player) x group by Creature, Card
            """, new { player }).ToLookup(x => x.Creature);
        var released = w.Released(player);
        // One that has learned is known by both its decks: what was seen of the old one was seen.
        int Kinds(Rival x) => x.Deck.Concat(Rivals.At(x.Name, released).Deck).DistinctBy(c => c.Name).Count();
        // How the drafts and the tournaments of the shops went.
        IReadOnlyList<DraftRow> Places(string kind) => w.Query<DraftRow>("select Subject [Set], isnull(convert(int, json_value(Detail, '$.place')), 0) Place from WorldDeed where PlayerId = @player and Kind = @kind order by DeedId", new { player, kind });
        return new GuideView(
            DateTime.SpecifyKind(w.Scalar<DateTime>("select Created from WorldPlayer where PlayerId = @player", new { player }), DateTimeKind.Utc),
            [.. duels.Select(x => x with { At = DateTime.SpecifyKind(x.At, DateTimeKind.Utc) })],
            [.. seen.Select(x => (Rival: Rivals.Of(x.Key), Cards: x)).Where(x => x.Rival is not null).Select(x => new SeenDeck(x.Rival.Name, Rivals.At(x.Rival.Name, released).DeckName, Kinds(x.Rival), [.. x.Cards.Select(c => new SeenCard(c.Card, c.Count))]))],
            w.Query<Purse>("select Kind, sum(iif(Coins > 0, Coins, 0)) Came, -sum(iif(Coins < 0, Coins, 0)) Went from WorldTrade where PlayerId = @player and Coins <> 0 and Kind <> 'granted' group by Kind", new { player }),
            w.Query<CountOf>("select Kind, count(*) Times from WorldDeed where PlayerId = @player group by Kind", new { player }),
            Places("draft"), Places("cup"),
            new(w.Query<CountOf>("select isnull(json_value(Detail, '$.how'), 'found') Kind, count(*) Times from WorldDeed where PlayerId = @player and Kind = 'card' group by isnull(json_value(Detail, '$.how'), 'found')", new { player }),
                w.Scalar<int>("select count(*) from WorldDeed where PlayerId = @player and Kind = 'card' and json_value(Detail, '$.foil') = 'true'", new { player }),
                w.Scalar<int>("select count(*) from WorldDeed where PlayerId = @player and Kind = 'opened'", new { player }),
                w.Scalar<int>("select count(*) from WorldDraft with (forceseek) where PlayerId = @player", new { player }),
                w.Scalar<int>("select isnull(sum(Count), 0) from WorldDeed where PlayerId = @player and Kind in ('sold', 'fenced')", new { player })));
    });

    /// <summary>A duel is over, and its match is still there to be looked at: what the player saw of the other's deck is written down.</summary>
    public void On(Deed deed)
    {
        if (deed.Kind != "duel" || Rivals.At(deed.Subject, store.Released(deed.Player)) is not { } rival)
            return;
        var id = store.Together(w => w.Single<string>("select top 1 MatchId from WorldAnte where PlayerId = @Player and Rival = @Subject and Won is not null order by AnteId desc", new { deed.Player, deed.Subject }));
        if (id is null)
            return;
        try
        {
            var match = matches.Get(id);
            var (view, _, lines) = match.Snapshot(0);
            Write(deed.Player, rival, Seen(rival, view, lines, match.Status().Seats[0].Main.Select(x => x.Name)));
        }
        catch (HubException)
        {
            // The match is gone already.
        }
    }

    /// <summary>
    /// Which of a deck's cards the player has seen, going by nothing but what their own screen showed: what lies on the table as it
    /// ends, and what the log told of on the way. The log doesn't say whose a card was, so one that is in the player's deck too has to lie there.
    /// </summary>
    public static IReadOnlyDictionary<string, int> Seen(Rival rival, SeatView view, IEnumerable<LogLine> lines, IEnumerable<string> own)
    {
        var there = (view?.Objects ?? []).Where(x => !x.Hidden && !x.Token && x.Owner != view.Viewer).Select(x => x.CardName ?? x.Name).CountBy(x => x ?? "").ToDictionary();
        foreach (var name in lines.SelectMany(x => x.Cards ?? []).Except(own))
            there.TryAdd(name, 1);
        return rival.Deck.Where(x => there.ContainsKey(x.Name)).ToDictionary(x => x.Name, x => Math.Min(x.Count, there[x.Name]));
    }

    void Write(int player, Rival rival, IReadOnlyDictionary<string, int> seen) => store.Together(w =>
    {
        foreach (var (card, count) in seen)
            if (w.Execute("update WorldSeen set Count = iif(Count < @count, @count, Count) where PlayerId = @player and Creature = @Name and Card = @card", new { player, rival.Name, card, count }) == 0)
                w.Execute("insert WorldSeen (PlayerId, Creature, Card, Count, At) values (@player, @Name, @card, @count, sysutcdatetime())", new { player, rival.Name, card, count });
    });
}
