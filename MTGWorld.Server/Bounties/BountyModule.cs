using System.Text.Json;
using MTGDuel.Server.Cards;

namespace MTGWorld.Server;

/// <summary>A bounty hanging in a town.</summary>
public sealed record BountyOffer(string Key, Bounty Bounty, BountyPrize Prize);
/// <summary>A town's board on a day. The day may be later than asked for, if the board has seen a later one.</summary>
public sealed record BoardView(int Town, int Day, IReadOnlyList<BountyOffer> Offers);
/// <summary>
/// A bounty the player has taken: from which town, and whether what it asks is done, so that any board will pay for it. For a
/// collection, <see cref="Fits"/> are the player's copies that would do, those they would miss least first.
/// </summary>
public sealed record HeldView(int Id, string Key, int Town, string TownName, int Land, bool Ready, Bounty Bounty, BountyPrize Prize, IReadOnlyList<int> Fits);
public sealed record BountiesView(IReadOnlyList<HeldView> Held, int Most, int Done);

/// <summary>The page reads a town's board: what day it is there, what could hang on it by what goes on, and the keys of those that hang there and are no longer so.</summary>
public sealed record ReadBoard(int Day, int Land, IReadOnlyList<Notice> Drafts = null, IReadOnlyList<string> Over = null);
public sealed record TakeBounty(int Town, string TownName, int Land, string Key);
public sealed record HandOver(IReadOnlyList<int> Copies = null);

/// <summary>
/// Bounties: what hangs on the towns' boards, fresh each day of the game's, what the player has taken, and what they are paid.
/// The client says where a hunted creature or a lost thing is and that a thing was picked up; everything that comes of it is
/// decided here. A hunted creature is dueled by the key "bounty/" and its number, which it goes by where others have the
/// name of a deck.
/// </summary>
public sealed class BountyModule(WorldStore store, WorldGame game, Market market, ICalendar calendar, Printings printings, CardPool pool, CardCatalog catalog) : IWorldModule
{
    /// <summary>How many a player can hold at a time.</summary>
    public const int Most = 3;
    /// <summary>What the key of a hunted creature begins with.</summary>
    public const string Prefix = "bounty/";

    public BountyBoards Boards { get; } = new(calendar, printings, market, pool, catalog);

    public string Key => "bounties";

    /// <summary>State is held, ready (all but paid), done, or left. BountyId is what a written one is called, to be offered once.</summary>
    public string Tables => """
        if object_id('WorldBounty') is null create table WorldBounty (
            HeldId int identity not null constraint PK_WorldBounty primary key, PlayerId int not null constraint FK_WorldBounty_Player references WorldPlayer on delete cascade,
            BountyId varchar(64) not null, [Key] varchar(80) not null, Town int not null, TownName nvarchar(100) not null, Land int not null, State varchar(8) not null, Posted nvarchar(max) not null,
            Took datetime2 not null, Closed datetime2 null, index IX_WorldBounty_Player (PlayerId, State));
        if object_id('WorldBountyBoard') is null create table WorldBountyBoard (
            PlayerId int not null constraint FK_WorldBountyBoard_Player references WorldPlayer on delete cascade, Town int not null, Day int not null, Offers nvarchar(max) not null,
            constraint PK_WorldBountyBoard primary key (PlayerId, Town));
        """;

    sealed record Row(int HeldId, string BountyId, string Key, int Town, string TownName, int Land, string State, string Posted)
    {
        public Posted Offer => Fair(JsonSerializer.Deserialize<Posted>(Posted, WorldStore.Json));
    }

    const string Columns = "select HeldId, BountyId, [Key], Town, TownName, Land, State, Posted from WorldBounty where PlayerId = @player";

    static IReadOnlyList<Row> Held(Work w, int player) => w.Query<Row>(Columns + " and State in ('held', 'ready') order by HeldId", new { player });

    static Row Need(Work w, int player, int id) =>
        w.Single<Row>(Columns.Replace("from WorldBounty", "from WorldBounty with (updlock)") + " and HeldId = @id and State in ('held', 'ready')", new { player, id }) ?? throw new RefusedException("You hold no such bounty.");

    public void Map(RouteGroupBuilder world)
    {
        var mine = world.MapGroup("/players/{id:int}/bounties");
        mine.MapGet("/board/{town:int}", (int id, int town, int day, int land) => Board(id, town, day, land));
        mine.MapPost("/board/{town:int}", (int id, int town, ReadBoard body) => Board(id, town, body.Day, body.Land, body.Drafts ?? [], body.Over));
        mine.MapPost("/take", (int id, TakeBounty body) => Take(id, body));
        mine.MapPost("/{held:int}/found", (int id, int held) => Found(id, held));
        mine.MapPost("/{held:int}/hand", (int id, int held, HandOver body) => Hand(id, held, body));
        mine.MapPost("/{held:int}/drop", (int id, int held) => Drop(id, held));
    }

    public object View(int player) => store.Together(w =>
    {
        var held = Held(w, player);
        var copies = held.Any(x => x.Offer.Bounty.Wants is not null) ? w.Copies(player, hold: false) : [];
        var carried = copies.Count > 0 ? w.Query<string>("select c.Name from WorldDeckCard c join WorldPlayer p on p.DeckId = c.DeckId where p.PlayerId = @player", new { player }).ToHashSet() : [];
        return new BountiesView([.. held.Select(x =>
        {
            var (key, bounty, prize) = x.Offer;
            var fits = bounty.Wants is { } wants ? copies.Where(c => Boards.Fits(wants, c)).OrderBy(c => carried.Contains(c.Name)).ThenBy(market.Worth).ThenBy(c => c.Id).Select(c => c.Id).ToList() : null;
            return new HeldView(x.HeldId, key, x.Town, x.TownName, x.Land, x.State == "ready" || fits is not null && Enough(bounty.Wants, copies, fits), bounty, prize, fits);
        })], Most, w.Scalar<int>("select count(*) from WorldBounty where PlayerId = @player and State = 'done'", new { player }));
    });

    static bool Enough(Wants wants, IReadOnlyList<Copy> copies, List<int> fits) =>
        (wants.Different ? copies.Where(x => fits.Contains(x.Id)).Select(x => x.Name).Distinct().Count() : fits.Count) >= wants.Count;

    void Exists(int player) => _ = store.Player(player) ?? throw new RefusedException("There is no such game.");

    /// <summary>
    /// What hangs in a town on a day: put up when it is first looked at that day, and the same until the next, but for what has been taken. With
    /// <paramref name="drafts"/> it is by what goes on in the player's world, and changes with that.
    /// </summary>
    public BoardView Board(int player, int town, int day, int land, IReadOnlyList<Notice> drafts = null, IReadOnlyList<string> over = null)
    {
        Exists(player);
        return store.Together(w =>
        {
            var (shown, offers) = Hanging(w, player, town);
            var mine = w.Query<(string Id, string Key, string State)>("select BountyId, [Key], State from WorldBounty with (updlock, holdlock) where PlayerId = @player", new { player });
            var taken = mine.Where(x => x.State != "left").Select(x => x.Key).ToHashSet();
            // News takes the place of what isn't, and what isn't so any more comes down, but nothing changes in a slot that was taken from.
            var stale = drafts is not null && offers is not null && offers.Any(x => !taken.Contains(x.Key) && (over?.Contains(x.Key) == true || !x.Strong && drafts.Any(d => d?.Strong == true && d.Bounty?.Kind == x.Bounty.Kind)));
            if (offers is null || shown < day || stale)
            {
                var elsewhere = w.Query<string>("select Offers from WorldBountyBoard where PlayerId = @player and Town <> @town and Day >= @day", new { player, town, day }).SelectMany(Read).Select(x => x.Bounty.Id);
                // One that was given up may turn up again, on another day.
                var gone = mine.Where(x => x.State != "left").Select(x => x.Id).Concat(elsewhere).Concat(offers?.Select(x => x.Bounty.Id) ?? []).ToHashSet();
                var (released, done) = (w.Released(player), mine.Where(x => x.State == "done").Select(x => x.Id).ToHashSet());
                // What was taken from the board today keeps its place, or there would be another at once.
                offers = drafts is null ? Boards.Draw(Random.Shared, land, released, gone, done)
                    : Boards.Hang(Random.Shared, land, released, drafts, shown < day || offers is null ? [] : [.. offers.Select(x => taken.Contains(x.Key) ? x with { Strong = true } : x)], gone, done, (over ?? []).Where(x => !taken.Contains(x)).ToHashSet());
                shown = Math.Max(shown, day);
                var json = JsonSerializer.Serialize(offers, WorldStore.Json);
                if (w.Execute("update WorldBountyBoard set Day = @day, Offers = @json where PlayerId = @player and Town = @town", new { player, town, day, json }) == 0)
                    w.Execute("insert WorldBountyBoard (PlayerId, Town, Day, Offers) values (@player, @town, @day, @json)", new { player, town, day, json });
            }
            return new BoardView(town, shown, [.. offers.Where(x => mine.All(m => m.Key != x.Key || m.State == "left")).Select(x => new BountyOffer(x.Key, x.Bounty, x.Prize))]);
        });
    }

    static Posted Fair(Posted x) => x with { Prize = BountyBoards.Sought(x.Prize, x.Bounty) };
    static IReadOnlyList<Posted> Read(string json) => [.. JsonSerializer.Deserialize<IReadOnlyList<Posted>>(json, WorldStore.Json).Select(Fair)];

    static (int Day, IReadOnlyList<Posted> Offers) Hanging(Work w, int player, int town) =>
        w.Query<(int Day, string Offers)>("select Day, Offers from WorldBountyBoard with (updlock, holdlock) where PlayerId = @player and Town = @town", new { player, town }) is [var x] ? (x.Day, Read(x.Offers)) : (-1, null);

    public PlayerView Take(int player, TakeBounty body)
    {
        Exists(player);
        store.Together(w =>
        {
            var offer = Hanging(w, player, body.Town).Offers?.FirstOrDefault(x => x.Key == body.Key) ?? throw new RefusedException("That one isn\u2019t on the board anymore.");
            if (Held(w, player).Count >= Most)
                throw new RefusedException($"You hold {Most} bounties already. Finish one, or give one up.");
            var name = body.TownName?.Trim() is { Length: > 0 } called ? called[..Math.Min(called.Length, 100)] : "a town";
            if (w.Execute("""
                insert WorldBounty (PlayerId, BountyId, [Key], Town, TownName, Land, State, Posted, Took) select @player, @id, @Key, @Town, @name, @Land, 'held', @posted, sysutcdatetime()
                where not exists (select 1 from WorldBounty with (updlock, holdlock) where PlayerId = @player and [Key] = @Key and State <> 'left')
                """, new { player, id = BountyBoards.Short(offer.Bounty.Id), offer.Key, body.Town, name, body.Land, posted = JsonSerializer.Serialize(offer, WorldStore.Json) }) == 0)
                throw new RefusedException("You have taken that one already.");
        });
        return game.Now(player);
    }

    public PlayerView Found(int player, int id)
    {
        store.Together(w =>
        {
            if (Need(w, player, id).Offer.Bounty.Kind != BountyBoards.Fetch)
                throw new RefusedException("There is nothing to be found for that one.");
            Ready(w, player, id);
        });
        return game.Now(player);
    }

    static bool Ready(Work w, int player, int id) => w.Execute("update WorldBounty set State = 'ready' where PlayerId = @player and HeldId = @id and State = 'held'", new { player, id }) > 0;

    /// <summary>Hands in what was asked for, at any town's board, and is paid for it: the cards of a collection, or word of a deed done.</summary>
    public PlayerView Hand(int player, int id, HandOver body)
    {
        store.Together(w =>
        {
            var row = Need(w, player, id);
            var (key, bounty, prize) = row.Offer;
            var coins = prize.Coins;
            if (bounty.Wants is { } wants)
            {
                var ids = (body?.Copies ?? []).Distinct().ToList();
                var owned = w.Copies(player).Where(x => !x.Stored).ToList();
                var given = owned.Where(x => ids.Contains(x.Id)).ToList();
                Boards.Check(wants, given);
                Receipts.Spared(w, player, owned, given);
                coins = prize.For(given.Sum(market.Worth));
                foreach (var copy in ids)
                    w.Take(player, copy, "bounty");
            }
            else if (row.State != "ready")
                throw new RefusedException(bounty.Kind == BountyBoards.Hunt ? $"{bounty.Name} hasn\u2019t been beaten yet." : "You haven\u2019t got it yet.");
            w.Execute("update WorldBounty set State = 'done', Closed = sysutcdatetime() where HeldId = @id", new { id });
            coins = coins * (100 + Gear.On(w, player).Bounty) / 100;
            w.Coins(player, coins);
            w.Note(player, "bounty", null, null, 0, coins);
            if (prize.Card is not null)
                w.Gain(player, new NewCopy(prize.Card, "bounty", bounty.Giver, prize.Set, prize.Foil));
            if (prize.Pack is not null)
                DraftStore.AddPacks(w, player, prize.Pack, 1, "bounty");
            w.Deed(player, "bounty", bounty.Id, 1, new { kind = bounty.Kind, name = bounty.Name, giver = bounty.Giver, creature = bounty.Creature, town = row.Town, townName = row.TownName, land = row.Land, coins, card = prize.Card, pack = prize.Pack });
        });
        return game.Now(player);
    }

    public PlayerView Drop(int player, int id)
    {
        store.Together(w =>
        {
            Need(w, player, id);
            w.Execute("update WorldBounty set State = 'left', Closed = sysutcdatetime() where HeldId = @id", new { id });
        });
        return game.Now(player);
    }

    static int? Hunted(string key) => key?.StartsWith(Prefix) == true && int.TryParse(key[Prefix.Length..], out var id) ? id : null;

    /// <summary>A hunted creature is stronger than others of its kind by its own life and a few more, plays their deck, and goes by its name.</summary>
    public Challenge Meet(int player, Challenge with)
    {
        if (Hunted(with.Rival) is not { } id)
            return null;
        var row = store.Together(w => Need(w, player, id));
        if (row.Offer.Bounty is not { Kind: BountyBoards.Hunt } bounty || row.State != "held" || BountyBook.Book.Of(bounty.Creature) is not { } creature)
            throw new RefusedException("That bounty is settled already.");
        return new Challenge(bounty.Creature, $"{bounty.Name}, {bounty.Title}", bounty.Strength, creature.Life, More: (bounty.Strength + 1) / 2 + (bounty.Mark == "giant" ? 1 : 0), Place: with.Place, Key: Prefix + id);
    }

    /// <summary>A hunted creature beaten is a bounty done, whatever becomes of the page it was played on.</summary>
    public void With(Work w, Deed deed)
    {
        // Every board is hung anew. What the player has taken stays theirs.
        if (deed.Kind == "turned")
            w.Execute("delete WorldBountyBoard where PlayerId = @Player", new { deed.Player });
        if (deed.Kind == "duel" && Hunted(deed.Get<string>("key")) is { } id && deed.Get<bool?>("won") == true)
            Ready(w, deed.Player, id);
    }
}
