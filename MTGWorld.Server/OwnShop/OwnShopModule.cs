using System.Text.Json;
using MTGDuel.Server.Cards;

namespace MTGWorld.Server;

/// <summary>A card on the player's own shelves: its copy, its color (0 to 4, 5 for none and 6 for several), what is written on it, for how many days it has stood there, and whether everybody has seen it in a store.</summary>
public sealed record OwnWareView(int Copy, string Name, int Color, int Price, int Label, int Days, bool Known);

/// <summary>Whoever is at the counter, as much of them as may be told.</summary>
public sealed record CallerView(int Seed, string Creature, string Wants, int Copy, string Name, string Set, bool Foil, int Wear, int Label, int Worth, int Yours, int Theirs, bool Taste, bool Restless);
public sealed record OwnRushView(string Set, int Minutes);

/// <summary>The shop as its owner has it. Earned is what has come over the counter in all, less what had to be given back.</summary>
public sealed record OwnShopView(int Town, string TownName, int Land, string Name, int Emblem, int Paint, int Paper, string Mat, IReadOnlyList<string> Trophies, int Cases, int Spots, IReadOnlyList<string> Guards,
    int Till, int Standing, int Charm, IReadOnlyList<OwnWareView> Shelf, OwnRushView Rush, IReadOnlyList<OwnNews> News, CallerView Caller, int Sales, long Earned);

/// <summary>The part of the player's view called ownshop: the shop, or null while they have none, what one costs, how much of a hundred anybody gives there for a card they have seen in a store, and the trophies the player has to put up.</summary>
public sealed record OwnPart(OwnShopView Shop, int Price, int Resale, int? Shelving, IReadOnlyDictionary<string, int> Guarding, IReadOnlyList<string> Won);

public sealed record OpenShop(int Town, string TownName, int Land, string Name, int Day = 0);
public sealed record ComeIn(int Day = 0);
/// <summary>What a copy goes for in the shop's town, how that is of a hundred of what it is worth elsewhere, and why (<see cref="Leaning"/>).</summary>
public sealed record OwnRate(int Rate, int Percent, string Why);
public sealed record LayOut(IReadOnlyList<LaidOut> Cards);
/// <summary>A copy to be laid out, for how much, and the grade on its label, or null for the true one.</summary>
public sealed record LaidOut(int Copy, int Price, int? Label = null);
public sealed record TakeIn(IReadOnlyList<int> Copies);
public sealed record Furnishing(string Name, int Emblem, int Paint, int Paper, string Mat, IReadOnlyList<string> Trophies);
public sealed record Fitting(string What);
public sealed record Reply(string Move);
/// <summary>What was said at the counter: how it ended or goes on, and for how many coins if it was settled.</summary>
public sealed record OwnAnswer(PlayerView Player, string Said, int? Coins = null, string Card = null);

/// <summary>
/// A shop of the player's own. The cards on its shelves are the player's very copies, put by (<see cref="Copy.Stored"/>) so that nothing else can
/// happen to them, with a row beside for what is on the label. Who came is worked out when the player does (<see cref="Custom.Mind"/>), from
/// the time that has gone by since anybody last looked; while they stand behind the counter, one comes after another
/// (<see cref="Next"/>), and that time isn't counted twice.
/// </summary>
public sealed class OwnShopModule(WorldStore store, WorldGame game, Market market, CardPool pool, Calendar calendar) : IWorldModule
{
    public string Key => "ownshop";

    public string Tables => """
        if object_id('WorldOwnShop') is null create table WorldOwnShop (
            PlayerId int not null constraint PK_WorldOwnShop primary key constraint FK_WorldOwnShop_Player references WorldPlayer on delete cascade,
            Town int not null, TownName nvarchar(60) not null, Land tinyint not null, Name nvarchar(40) not null, Json nvarchar(max) not null, Since datetime2 not null, Seen datetime2 not null);
        if object_id('WorldOwnWare') is null create table WorldOwnWare (
            PlayerId int not null constraint FK_WorldOwnWare_Player references WorldPlayer on delete cascade, CopyId int not null, Label tinyint not null, Price int not null, Since datetime2 not null,
            constraint PK_WorldOwnWare primary key (PlayerId, CopyId));
        """;

    /// <summary>The longest name that fits on the sign.</summary>
    public const int Longest = 24;
    public const int Emblems = 8, Paints = 8, Papers = 6, MostTrophies = 4, Dearest = 100_000;
    /// <summary>Ways a card may have come that everybody has seen the price of.</summary>
    static readonly HashSet<string> OverACounter = ["bought", "swapped"];

    sealed record Row(int Town, string TownName, int Land, string Name, string Json, DateTime Seen);
    sealed record WareRow(int CopyId, int Label, int Price, DateTime Since);
    sealed class Shop(Row row, Place place, OwnBooks books, List<OwnWare> shelf)
    {
        public Place Place => place;
        public Row Row => row;
        public OwnBooks Books => books;
        public List<OwnWare> Shelf => shelf;
    }

    readonly Random _chance = Random.Shared;
    /// <summary>Creatures by the place of the set they come out with.</summary>
    readonly Lazy<(string Name, int Set)[]> _creatures = new(() => [.. Rivals.All.Select(x => (x.Name, calendar.FirstSet(x.Name)?.Index ?? int.MaxValue))]);
    IReadOnlyList<string> Creatures(int released) => [.. _creatures.Value.Where(x => x.Set <= released).Select(x => x.Name)];

    public void Map(RouteGroupBuilder world)
    {
        var shop = world.MapGroup("/players/{id:int}/ownshop");
        shop.MapPost("/open", (int id, OpenShop body) => Open(id, body));
        shop.MapPost("/enter", (int id, ComeIn body) => new { Player = Enter(id, day: body.Day) });
        shop.MapGet("/rates", (int id) => Rates(id));
        shop.MapPost("/read", (int id) => new { Player = Read(id) });
        shop.MapPost("/lay", (int id, LayOut body) => new { Player = Lay(id, body.Cards) });
        shop.MapPost("/take", (int id, TakeIn body) => new { Player = Take(id, body.Copies) });
        shop.MapPost("/till", (int id) => new { Player = Empty(id) });
        shop.MapPost("/furnish", (int id, Furnishing body) => new { Player = Furnish(id, body) });
        shop.MapPost("/fit", (int id, Fitting body) => new { Player = Fit(id, body.What) });
        shop.MapPost("/next", (int id) => new { Player = Next(id) });
        shop.MapPost("/say", (int id, Reply body) => Say(id, body.Move));
    }

    Shop Find(Work w, int player)
    {
        var row = w.Single<Row>("select Town, TownName, convert(int, Land) Land, Name, Json, Seen from WorldOwnShop with (updlock, holdlock) where PlayerId = @player", new { player });
        if (row is null)
            return null;
        var wares = w.Query<WareRow>("select CopyId, convert(int, Label) Label, Price, Since from WorldOwnWare with (updlock) where PlayerId = @player order by Since, CopyId", new { player });
        var copies = wares.Count == 0 ? [] : w.Copies(player).ToDictionary(x => x.Id);
        var books = JsonSerializer.Deserialize<OwnBooks>(row.Json, WorldStore.Json);
        var place = new Place(w.Scalar<int>("select Seed from WorldPlayer where PlayerId = @player", new { player }), row.Town, row.Land, books.Day, w.Released(player));
        return new(row, place, books, [.. wares.Where(x => copies.ContainsKey(x.CopyId)).Select(x => Ware(place, copies[x.CopyId], x))]);
    }

    /// <summary>Everything about what a card is worth here goes through this and nothing else.</summary>
    int Rate(Place at, Copy c, int wear) => market.Here(at, c.Name, c.Set, wear, c.Foil);
    OwnWare Ware(Place at, Copy c, WareRow x) => new(c.Id, c.Name, c.Set, c.Foil, c.Wear, x.Label, x.Price, Rate(at, c, c.Wear), Rate(at, c, Math.Min(c.Wear, Condition.Grades[x.Label].From)), x.Since, OverACounter.Contains(c.How), c.Fake, Fakes.Craft(c.Flaw), pool.Card(c.Name));
    static int GradeOf(int wear) => Array.IndexOf(Condition.Grades, Condition.Of(wear));

    Shop Have(Work w, int player) => Find(w, player) ?? throw new RefusedException("You haven\u2019t a shop.");
    static void Keep(Work w, int player, Shop shop, DateTime? seen = null) => w.Execute("update WorldOwnShop set Json = @json, Seen = isnull(@seen, Seen) where PlayerId = @player", new { player, json = JsonSerializer.Serialize(shop.Books, WorldStore.Json), seen });

    public object View(int player) => store.Together(w =>
    {
        var won = w.Query<string>("select distinct concat(Kind, '/', Subject) from WorldDeed where PlayerId = @player and Kind in ('guardian', 'dungeon')", new { player });
        var shop = Find(w, player);
        return new OwnPart(shop is null ? null : View(shop), Custom.Price, Terms.Gives(100, true), shop?.Books.Cases < Custom.Shelving.Length ? Custom.Shelving[shop.Books.Cases] : null, Custom.Guarding, won);
    });

    static OwnShopView View(Shop shop)
    {
        var (row, b, now) = (shop.Row, shop.Books, DateTime.UtcNow);
        return new(row.Town, row.TownName, row.Land, row.Name, b.Emblem, b.Paint, b.Paper, b.Mat, b.Trophies, b.Cases, b.Cases * Custom.Spots, b.Guards, b.Till, (int)Math.Round(b.Standing), (int)Math.Round(b.Charm * 100),
            [.. shop.Shelf.Select(x => new OwnWareView(x.Copy, x.Name, ColorOf(x.Card), x.Price, x.Label, Math.Max(0, (int)((now - x.Since) / Custom.Day)), x.Known))], b.Rushed(now) ? new(b.Rush.Set, (int)Math.Ceiling((b.Rush.Until - now).TotalMinutes)) : null, b.News,
            b.Caller is { } c ? new(c.Seed, c.Creature, c.Wants, c.Copy, c.Name, c.Set, c.Foil, c.Wear, c.Label, c.Worth, c.Yours, c.Theirs, c.Taste, c.Patience <= 0) : null, b.Sales, b.Earned);
    }

    static int ColorOf(PoolCard card) => card?.Colors.Count switch { 1 => "WUBRG".IndexOf(card.Colors[0][0]) is >= 0 and var i ? i : 5, > 1 => 6, _ => 5 };

    static string Named(string name)
    {
        var said = string.Join(' ', (name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return said.Length is 0 or > Longest || said.Any(char.IsControl) ? throw new RefusedException($"The sign has room for {Longest} letters, and wants at least one.") : said;
    }

    /// <summary>Buys the empty shop of a town that counts the player as a friend. There is only ever one.</summary>
    public OwnAnswer Open(int player, OpenShop body)
    {
        var name = Named(body.Name);
        game.Now(player);
        store.Together(w =>
        {
            if (Find(w, player) is { } had)
                throw new RefusedException($"You have a shop, in {had.Row.TownName}. Nobody can be in two shops.");
            if (w.Single<string>("select Name from WorldLink where PlayerId = @player and Town = @Town", new { player, body.Town }) is not { } town)
                throw new RefusedException("The town only sells this shop to a friend. Help the town out, and come back.");
            w.Coins(player, -Custom.Price);
            w.Note(player, "ownshop", null, null, 0, -Custom.Price);
            w.Execute("insert WorldOwnShop (PlayerId, Town, TownName, Land, Name, Json, Since, Seen) values (@player, @Town, @named, @land, @name, @json, sysutcdatetime(), sysutcdatetime())",
                new { player, body.Town, named = town, land = Math.Clamp(body.Land, 0, 8), name, json = JsonSerializer.Serialize(new OwnBooks { Day = Math.Max(0, body.Day) }, WorldStore.Json) });
            w.Deed(player, "ownshop", name, 1, new { town = body.Town, coins = Custom.Price });
        });
        return new(game.Now(player), "yours");
    }

    /// <summary>Works out what happened since anybody last looked, and settles it with the player's cards and coins.</summary>
    void Reckon(Work w, int player, Shop shop, DateTime now)
    {
        if (now <= shop.Row.Seen)
            return;
        var came = Custom.Mind(shop.Books, shop.Shelf, shop.Row.Seen, now, _chance, Creatures(w.Released(player)));
        if (Custom.Shut(shop.Row.Seen, now) is { TotalSeconds: >= 1 } shut)
            w.Execute("update WorldOwnWare set Since = dateadd(second, @seconds, Since) where PlayerId = @player", new { player, seconds = (int)Math.Min(int.MaxValue, shut.TotalSeconds) });
        foreach (var (x, coins) in came.Sold)
            Gone(w, player, x.Copy, "sold", coins, shop.Row.Town);
        foreach (var x in came.Torn)
            Gone(w, player, x.Copy, "torn", 0, shop.Row.Town);
        // What burglars take goes the way of all that robbers take: a pawnshop has it, or it turns up on some other robber.
        if (came.Stolen is { } stolen && Gone(w, player, stolen.Copy, "stolen", 0, shop.Row.Town) is { } copy)
        {
            w.Execute("insert WorldTaken (PlayerId, Robber, Coins, Name, Copy, State, At) values (@player, @by, 0, @Name, @json, 2, sysutcdatetime())",
                new { player, by = shop.Books.News.FindLast(n => n.Kind == "burgled card")?.With ?? "hush", copy.Name, json = JsonSerializer.Serialize(copy with { Stored = false }, WorldStore.Json) });
            w.Deed(player, "burgled", copy.Name);
        }
        if (came.StolenCoins > 0)
        {
            w.Note(player, "stolen", null, null, 0, -came.StolenCoins);
            w.Deed(player, "burgled", null, 1, new { coins = came.StolenCoins });
        }
        if (came.Refunded > 0)
        {
            var paid = Math.Min(came.Owed, w.Scalar<int>("select Coins from WorldPlayer with (updlock) where PlayerId = @player", new { player }));
            if (paid > 0)
                w.Coins(player, -paid);
            w.Note(player, "refund", null, null, 0, -(came.Refunded - came.Owed + paid));
        }
    }

    static Copy Gone(Work w, int player, int copy, string how, int coins, int town)
    {
        w.Execute("delete WorldOwnWare where PlayerId = @player and CopyId = @copy", new { player, copy });
        var was = w.Take(player, copy, how, null, coins);
        if (was is not null && how == "sold")
            w.Deed(player, "sold", was.Name, 1, new { shop = town, own = true, coins });
        return was;
    }

    PlayerView Do(int player, Action<Work, Shop> act, DateTime? at = null)
    {
        store.Together(w =>
        {
            var (shop, now) = (Have(w, player), at ?? DateTime.UtcNow);
            // While somebody stands at the counter the player is there too.
            if (shop.Books.Caller is not { } c || now - c.Came > Custom.Waits)
            {
                shop.Books.Caller = null;
                Reckon(w, player, shop, now);
            }
            act(w, shop);
            Keep(w, player, shop, now);
        });
        return game.Now(player);
    }

    /// <summary>The player comes in, and hears what became of things. Prices go by this day until they come in again.</summary>
    public PlayerView Enter(int player, DateTime? now = null, int day = 0) => Do(player, (_, shop) => shop.Books.Day = Math.Max(shop.Books.Day, day), now);

    /// <summary>What each of the player's copies goes for in the shop's town. A fake goes for what it pretends to be, and nobody is told here.</summary>
    public IReadOnlyDictionary<int, OwnRate> Rates(int player) => store.Together(w =>
    {
        var at = Have(w, player).Place;
        return w.Copies(player).Where(c => market.Of(c.Name) is not null && !Starters.IsFree(c.Name)).ToDictionary(c => c.Id, c => market.Lean(at, c.Name, c.Set) is var lean ? new OwnRate(Rate(at, c, c.Wear), lean.Percent, lean.Why) : null);
    });

    /// <summary>They have read the news.</summary>
    public PlayerView Read(int player) => Do(player, (_, shop) => shop.Books.News.Clear());

    /// <summary>Lays cards out, or writes them another label. One that costs less than it did is looked at again.</summary>
    public PlayerView Lay(int player, IReadOnlyList<LaidOut> cards) => Do(player, (w, shop) =>
    {
        var copies = w.Copies(player);
        foreach (var x in (cards ?? []).DistinctBy(x => x.Copy))
        {
            var copy = copies.FirstOrDefault(c => c.Id == x.Copy) ?? throw new RefusedException("You haven\u2019t got that.");
            if (x.Price is < 1 or > Dearest)
                throw new RefusedException("That price won\u2019t do. Pick another.");
            var (grade, label) = (GradeOf(copy.Wear), x.Label ?? GradeOf(copy.Wear));
            if (label < 0 || label > grade)
                throw new RefusedException("This card is in better condition than your label says.");
            if (shop.Shelf.Find(o => o.Copy == x.Copy) is { } there)
            {
                w.Execute("update WorldOwnWare set Price = @Price, Label = @label, Since = iif(@less = 1, sysutcdatetime(), Since) where PlayerId = @player and CopyId = @Copy", new { player, x.Price, label, x.Copy, less = x.Price * 20 <= there.Price * 19 });
                continue;
            }
            if (market.Of(copy.Name) is null || Starters.IsFree(copy.Name))
                throw new RefusedException("Nobody buys basic lands. They are free everywhere.");
            if (copy.Stored)
                throw new RefusedException("You haven\u2019t got that at hand.");
            if (shop.Shelf.Count >= shop.Books.Cases * Custom.Spots)
                throw new RefusedException("The shelves are full.");
            var needed = w.Scalar<int>("select isnull(sum(c.Count), 0) from WorldDeckCard c join WorldPlayer p on p.DeckId = c.DeckId where p.PlayerId = @player and c.Name = @Name", new { player, copy.Name });
            var laid = shop.Shelf.Select(o => o.Copy).ToHashSet();
            if (copies.Count(c => c.Name == copy.Name && !c.Stored && !laid.Contains(c.Id)) - 1 < needed)
                throw new RefusedException($"Your deck needs {copy.Name}. Take it out of the deck first.");
            w.Execute("insert WorldOwnWare (PlayerId, CopyId, Label, Price, Since) values (@player, @Copy, @label, @Price, sysutcdatetime())", new { player, x.Copy, label, x.Price });
            w.Execute("update WorldCopy set Stored = 1 where PlayerId = @player and CopyId = @Copy", new { player, x.Copy });
            shop.Shelf.Add(Ware(shop.Place, copy, new(copy.Id, label, x.Price, DateTime.UtcNow)));
        }
    });

    /// <summary>Takes cards off the shelves again.</summary>
    public PlayerView Take(int player, IReadOnlyList<int> copies) => Do(player, (w, shop) =>
    {
        foreach (var copy in shop.Shelf.Select(x => x.Copy).Intersect(copies ?? []))
        {
            w.Execute("delete WorldOwnWare where PlayerId = @player and CopyId = @copy", new { player, copy });
            w.Execute("update WorldCopy set Stored = 0 where PlayerId = @player and CopyId = @copy", new { player, copy });
        }
    });

    /// <summary>Empties the honesty box into the player's purse. The coins were written down as they came in.</summary>
    public PlayerView Empty(int player) => Do(player, (w, shop) =>
    {
        w.Coins(player, shop.Books.Till);
        shop.Books.Till = 0;
    });

    public PlayerView Furnish(int player, Furnishing body) => Do(player, (w, shop) =>
    {
        var name = Named(body.Name);
        static int Of(int x, int many) => x >= 0 && x < many ? x : throw new RefusedException("There is no such thing in the catalog.");
        var b = shop.Books;
        (b.Emblem, b.Paint, b.Paper) = (Of(body.Emblem, Emblems), Of(body.Paint, Paints), Of(body.Paper, Papers));
        if (body.Mat is { } mat && (Swag.Of(mat)?.Kind != "mats" || w.Scalar<int?>("select 1 from WorldSwag where PlayerId = @player and [Key] = @mat", new { player, mat }) is null))
            throw new RefusedException("You haven\u2019t a mat like that.");
        b.Mat = body.Mat;
        var trophies = (body.Trophies ?? []).Distinct().ToList();
        if (trophies.Count > MostTrophies)
            throw new RefusedException("The wall is full.");
        foreach (var x in trophies.Select(x => x.Split('/', 2)))
            if (x is not [("guardian" or "dungeon") and var kind, var subject] || w.Scalar<int?>("select top 1 1 from WorldDeed where PlayerId = @player and Kind = @kind and Subject = @subject", new { player, kind, subject }) is null)
                throw new RefusedException("You haven\u2019t won that yet.");
        b.Trophies = trophies;
        w.Execute("update WorldOwnShop set Name = @name where PlayerId = @player", new { player, name });
    });

    /// <summary>Has another shelf put up, or sees to the burglars.</summary>
    public PlayerView Fit(int player, string what) => Do(player, (w, shop) =>
    {
        var b = shop.Books;
        int cost;
        if (what == "case")
        {
            cost = b.Cases < Custom.Shelving.Length ? Custom.Shelving[b.Cases] : throw new RefusedException("There is no wall left to put one on.");
            b.Cases++;
        }
        else
        {
            cost = Custom.Guarding.TryGetValue(what ?? "", out var coins) ? coins : throw new RefusedException("There is no such thing in the catalog.");
            if (b.Guards.Contains(what))
                throw new RefusedException("You have that already.");
            b.Guards.Add(what);
        }
        w.Coins(player, -cost);
        w.Note(player, "ownshop", null, null, 0, -cost);
    });

    /// <summary>The player stands behind the counter: whoever is there, or, if it is time, somebody new. One nobody serves goes away by themselves.</summary>
    public PlayerView Next(int player, DateTime? at = null)
    {
        store.Together(w =>
        {
            var (shop, now) = (Have(w, player), at ?? DateTime.UtcNow);
            var b = shop.Books;
            if (b.Caller is { } c && now - c.Came <= Custom.Waits || now - b.Called < (b.Rushed(now) ? Custom.InRush : Custom.Between))
                return;
            b.Caller = null;
            // Those who came while nobody was behind the counter have been and gone; but a minute between two customers is no absence.
            if (now - shop.Row.Seen > Custom.Waits)
                Reckon(w, player, shop, now);
            var released = w.Released(player);
            b.Caller = Custom.Call(b, shop.Shelf, now, _chance, Creatures(released), () => Offered(shop.Place));
            b.Called = now;
            Keep(w, player, shop, now);
        });
        return game.Now(player);
    }

    (string, string, int, int)? Offered(Place at)
    {
        var released = at.Released;
        var luck = _chance.NextDouble();
        if (market.Draw(_chance, luck < 0.5 ? 0 : luck < 0.85 ? 1 : 2, released, x => x.Price is >= 3 and <= 400) is not { } card)
            return null;
        var wear = _chance.Next(2) == 0 ? 0 : Condition.Worn(_chance, "used");
        var set = store.Printings.Any(_chance, card.Name, released);
        return (card.Name, set, wear, market.Here(at, card.Name, set, wear, false));
    }

    /// <summary>Answers whoever stands at the counter (<see cref="Custom.Haggle"/>).</summary>
    public OwnAnswer Say(int player, string move, DateTime? at = null)
    {
        var (said, coins, card) = store.Together<(string, int?, string)>(w =>
        {
            var (shop, now) = (Have(w, player), at ?? DateTime.UtcNow);
            var b = shop.Books;
            if (b.Caller is not { } c)
                throw new RefusedException("There is nobody there any more.");
            (string, int?, string) Done(string said, int? coins = null)
            {
                Keep(w, player, shop, now);
                return (said, coins, c.Name);
            }
            // One who is being talked to doesn't walk off.
            void Off() { b.Caller = null; b.Called = now; }
            if (c.Wants == "talk")
            {
                Off();
                return Done("gone");
            }
            var x = shop.Shelf.Find(o => o.Copy == c.Copy);
            if (c.Wants == "buy" && x is null)
            {
                Off();
                return Done("gone");
            }
            (string Set, int Worth)? pack = move == "pack" ? Pack(w, player) ?? throw new RefusedException("You have no pack to throw in.") : null;
            var (next, price, answer) = Custom.Haggle(c, move, _chance, pack?.Worth ?? 0);
            if (price is not { } settled)
            {
                if (next is null)
                {
                    Off();
                    if (answer == "left")
                        Custom.Sulk(b);
                }
                else
                    b.Caller = next with { Came = now };
                return Done(answer);
            }
            Off();
            if (c.Wants == "sell")
            {
                w.Coins(player, -settled);
                // The store down the street hears of it, and never gives more for it than this.
                Receipts.Write(w, player, w.Gain(player, new NewCopy(c.Name, "counter", $"your own counter, in {shop.Row.TownName}", c.Set, c.Foil, c.Wear), null, -settled), shop.Row.Town, settled);
                w.Deed(player, "bought", c.Name, 1, new { shop = shop.Row.Town, own = true, coins = settled });
                return Done(answer, settled);
            }
            if (!Custom.Sell(b, c, x, settled, now, _chance, pack is not null))
            {
                if (x.Fake)
                    Gone(w, player, x.Copy, "torn", 0, shop.Row.Town);
                return Done(x.Fake ? "fake" : "worn");
            }
            if (pack is { } given)
                w.Execute("update top (1) WorldPack set Opened = sysutcdatetime(), Source = 'given' where PlayerId = @player and SetCode = @Set and Opened is null", new { player, given.Set });
            Gone(w, player, x.Copy, "sold", settled, shop.Row.Town);
            return Done(answer, settled);
        });
        return new(game.Now(player), said, coins, card);
    }

    /// <summary>The cheapest pack the player hasn't opened.</summary>
    (string Set, int Worth)? Pack(Work w, int player) =>
        w.Query<string>("select distinct SetCode from WorldPack where PlayerId = @player and Opened is null", new { player }).Select(x => calendar.Set(x)).Where(x => x is not null).Select(x => ((string Set, int Worth)?)(x.Code, MTGWorld.Server.Pack.Price(x, market))).MinBy(x => x.Value.Worth);

    /// <summary>A set that comes out is the talk of the town for a while.</summary>
    public void With(Work w, Deed deed)
    {
        if (deed.Kind is not ("release" or "turned") || Find(w, deed.Player) is not { } shop || calendar.Sets.FirstOrDefault(x => x.Key == deed.Subject) is not { } set)
            return;
        // Put back to an older set, the calendar has nobody talk of one that isn't out.
        shop.Books.Rush = deed.Get<int?>("from") > set.Index ? null : new(set.Code, DateTime.UtcNow + Custom.Talk);
        Keep(w, deed.Player, shop);
    }
}
