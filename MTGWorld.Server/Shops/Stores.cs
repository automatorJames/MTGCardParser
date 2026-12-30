using System.Text.Json;
using MTGDuel.Server.Cards;

namespace MTGWorld.Server;

/// <summary>What the client has of a store. Gives is what is given for each copy the player has at hand, by its id, and Fours what for each of four alike; at the treehouses Gives is what it counts for in a swap.</summary>
public sealed record StoreView(int Id, int Grade, int Land, string Kind, int Percent, string Taste, IReadOnlyList<ShopCard> Cards, IReadOnlyDictionary<int, int> Gives, IReadOnlyDictionary<int, int> Fours, int MinutesLeft, int? Needs,
    IReadOnlyList<SleeveView> Sleeves, IReadOnlyList<LotView> Lots, IReadOnlyList<DoubtView> Tray, DiceView Dice, int Slip, int Mystery, SignsView Signs, MissingView Missing, GlassView Glass, TalkView Talk);
/// <summary>A lot as the player may see it. Next is the least they may bid.</summary>
public sealed record LotView(string Name, string Set, bool Foil, int Worth, int Bid, int Next, int? Leader, bool? Won);
/// <summary>One on the doubtful tray. A flaw is shown with it, as with any copy, and nobody says a word of it.</summary>
public sealed record DoubtView(int Id, string Name, string Set, int Price, int Wear, string Flaw);
/// <summary>What one can throw for, with what is staked for it; and the throw that is on the anvil, if one is.</summary>
public sealed record DiceView(IReadOnlyList<DicePrizeView> Prizes, Throw Now);
public sealed record DicePrizeView(string Key, string Name, int Stake);

/// <summary>What came of something: whatever of these it was, with the player and the store as they are now. Coins is what came out of the slot.</summary>
public sealed record StoreAnswer(PlayerView Player, StoreView Store, IReadOnlyList<Bidding> Said = null, IReadOnlyList<WonCard> Cards = null, int[] Yours = null, int[] Theirs = null, bool? Won = null, decimal? Score = null, bool? Fake = null, int? Coins = null, string Odd = null);
public sealed record WonCard(string Name, string Set, bool Foil, int Copy);

/// <summary>What the client sends: a ware for its price (and whether four of them), copies for theirs, or copies for a ware.</summary>
public sealed record StoreDeal(int? Ware, int Price, IReadOnlyList<int> Copies, bool Four, string Where);
public sealed record LotBid(int Lot, int? Bid, string Where);
public sealed record DiceThrow(string Prize, int? Again, string Where);
public sealed record StallDeal(int? Id, string Where);

/// <summary>
/// The game stores of the five colors and of the land without one. What is on the shelves is kept as any shop's is
/// (WorldShop, WorldShelf); a store keeps its stalls beside that until it is stocked anew, which is every day of the game.
/// </summary>
public sealed partial class Stores(WorldStore store, WorldGame game, Market market, CardPool pool, Calendar calendar)
{
    public const string Tables = """
        if object_id('WorldTownStore') is null create table WorldTownStore (
            PlayerId int not null constraint FK_WorldTownStore_Player references WorldPlayer on delete cascade, ShopId int not null, Land tinyint not null, Json nvarchar(max) not null,
            constraint PK_WorldTownStore primary key (PlayerId, ShopId));
        if object_id('WorldSlip') is null create table WorldSlip (
            CopyId int not null constraint PK_WorldSlip primary key, PlayerId int not null constraint FK_WorldSlip_Player references WorldPlayer on delete cascade, Score decimal(3, 1) not null);
        """;

    /// <summary>Minutes until a store has new cards, which are a day of the game.</summary>
    public const int Day = 10;
    /// <summary>What a slip costs.</summary>
    public const int Slip = 5;

    /// <summary>What a store keeps past its shelves. Stocked is when its shelves were filled, as these go when those do.</summary>
    /// <remarks>
    /// The rest outlasts that: the day it was by the client's clock when the player was last in, the towns nearby, what is in the cabinet, in which
    /// spell the keeper was last brought what they were missing (<see cref="Market.Spell"/>), and how often that has been.
    /// </remarks>
    sealed record Kept(long Stocked, IReadOnlyList<Lot> Lots, IReadOnlyList<Doubt> Tray, Throw Throw, int Day = 0, IReadOnlyList<int> Near = null, Glass Glass = null, int Given = -1, int Favors = 0);
    sealed record Open(WorldPlayer Player, int Shop, int Grade, Terms Terms, Place Place, IReadOnlyList<Shelved> Shelf, DateTime Stocked, Kept Kept, Does Does)
    {
        public int Released => Place.Released;
        /// <summary>What is asked for a card worth so much. Where they swap there are no coins to be saved.</summary>
        public int Asks(int worth) => Gear.Asks(Terms.Asks(worth), worth, Terms.Land == Terms.Green ? 0 : Does.Buy);
        public int Four(int worth) => Asks(worth) * 3;
    }

    readonly Random _chance = Random.Shared;

    /// <summary>The store as it is now, stocked if it is a new day. The plain card shops of the other lands are known here too, but only for their cabinets.</summary>
    /// <param name="day">Which of the game's days it is, which the client knows; prices go by it until the player comes in again.</param>
    /// <param name="near">The towns nearby that have a store, by their numbers.</param>
    Open Enter(int id, int shop, int? grade = null, int? land = null, int? day = null, IReadOnlyList<int> near = null)
    {
        var player = store.Player(id) ?? throw new RefusedException("There is no such game.");
        var known = store.Together(w => w.Query<(int Land, string Json)>("select convert(int, Land), Json from WorldTownStore where PlayerId = @id and ShopId = @shop", new { id, shop })) is [var row] ? row : (Land: land ?? -1, Json: null);
        var where = known.Land;
        if (where is < 0 or > 8)
            throw new RefusedException("There is no store like that here.");
        var last = known.Json is null ? null : JsonSerializer.Deserialize<Kept>(known.Json, WorldStore.Json);
        var now = Math.Max(day ?? 0, last?.Day ?? 0);
        near = near is { Count: > 0 } ? [.. near.Where(t => t != shop).Distinct().Take(6)] : last?.Near ?? [];
        var kind = Math.Clamp(grade ?? store.Grade(id, shop) ?? 0, 0, Market.Grades.Length - 1);
        var released = store.Released(id);
        var place = new Place(player.Seed, shop, where, now, released);
        var (shelf, stocked) = store.Shop(id, shop, kind, TimeSpan.FromMinutes(place.ByTheBook ? Market.RestockMinutes : Day), () => place.ByTheBook ? market.Stock(_chance, kind, released, store.Printings) : Stock(_chance, place, kind, near));
        if (store.Together(w => WishModule.Lay(w, market, id, place)))
            shelf = store.Shop(id, shop, kind, TimeSpan.MaxValue, () => []).Cards;
        return store.Together(w =>
        {
            var json = w.Single<string>("select Json from WorldTownStore with (updlock, holdlock) where PlayerId = @id and ShopId = @shop", new { id, shop });
            var kept = json is null ? null : JsonSerializer.Deserialize<Kept>(json, WorldStore.Json);
            if (kept is null || kept.Stocked != stocked.Ticks || kept.Day != now || !(kept.Near ?? []).SequenceEqual(near))
            {
                // Dice that were on the anvil overnight are still on it.
                if (kept is null || kept.Stocked != stocked.Ticks)
                    kept = (kept ?? new(0, null, null, null)) with { Stocked = stocked.Ticks, Lots = where == Terms.Blue ? Lots(_chance, kind, place) : [], Tray = where == Terms.Black ? Tray(_chance, kind, place) : [] };
                kept = kept with { Day = now, Near = near, Glass = kept.Glass is null || kept.Glass.Sold && now >= kept.Glass.Day + EmptyDays ? Display(_chance, now, released) : kept.Glass };
                if (json is null)
                    w.Execute("insert WorldTownStore (PlayerId, ShopId, Land, Json) values (@id, @shop, @where, @json)", new { id, shop, where, json = JsonSerializer.Serialize(kept, WorldStore.Json) });
                else
                    Keep(w, id, shop, kept);
            }
            return new Open(player, shop, kind, Terms.Of(player.Seed, shop, where), place, shelf, stocked, kept, Gear.On(w, id));
        });
    }

    static void Keep(Work w, int id, int shop, Kept kept) =>
        w.Execute("update WorldTownStore set Json = @json where PlayerId = @id and ShopId = @shop", new { id, shop, json = JsonSerializer.Serialize(kept, WorldStore.Json) });

    /// <summary>What was kept, held for this work: nobody else bids on it meanwhile.</summary>
    static Kept Held(Work w, int id, int shop) =>
        JsonSerializer.Deserialize<Kept>(w.Single<string>("select Json from WorldTownStore with (updlock, holdlock) where PlayerId = @id and ShopId = @shop", new { id, shop }), WorldStore.Json);

    bool Likes(Terms terms, string card) => pool.Card(card) is { } x && terms.Taste.Likes(x);
    int Worth(Open at, Shelved x) => market.Here(at.Place, x.Name, x.Set, x.Wear, x.Foil);
    static bool Locked(Open x, int worth) => Market.Grades[x.Grade].Worth > worth;

    /// <summary>
    /// The day's cards. Every other one is of the land's own color, or without one in the middle. The guild halls have commons by the
    /// four, the pawnbrokers what has been through something, and the machine nothing that has been touched. Now and then there is one
    /// that is being missed in a town nearby, and never the one that is missed here.
    /// </summary>
    public IReadOnlyList<Ware> Stock(Random _chance, Place at, int grade, IReadOnlyList<int> near)
    {
        var (land, released) = (at.Land, at.Released);
        var g = Market.Grades[grade];
        var stock = new Dictionary<string, Ware>();
        var missing = market.Missing(at);
        bool Own(string card) => pool.Card(card) is { } x && (land == Terms.Middle ? x.Colors.Count == 0 : x.Colors.Contains("WUBRG"[land].ToString()));
        for (var rarity = 0; rarity < g.Shelves.Length; rarity++)
            for (var n = 0; n < g.Shelves[rarity]; n++)
            {
                var own = _chance.Next(2) == 0;
                bool May(CardValue x) => x.Price <= g.Dearest && x.Name != missing && !stock.ContainsKey(x.Name) && (!own || Own(x.Name));
                if (Enumerable.Range(0, g.Picks).Select(_ => market.Draw(_chance, rarity, released, May)).MaxBy(x => x?.Price ?? 0) is not { } card)
                    continue;
                var used = _chance.NextDouble() < Condition.UsedChance;
                var wear = land switch { Terms.Black => _chance.Next(30, 95), Terms.Middle => 0, _ => used ? Condition.Worn(_chance, "used") : 0 };
                var foil = Condition.IsFoil(_chance) || land == Terms.Middle && _chance.Next(16) == 0;
                var count = land switch { Terms.White when rarity == 0 && n < 5 => 4, Terms.Black or Terms.Middle => 1, _ => rarity == 0 && wear == 0 ? _chance.Next(1, 4) : 1 };
                stock.Add(card.Name, new Ware(card.Name, count, store.Printings.Any(_chance, card.Name, released), foil, land == Terms.White && count == 4 ? 0 : wear));
            }
        foreach (var town in near ?? [])
            if (_chance.NextDouble() < Luckily && market.Missing(at with { Town = town }) is { } sought && sought != missing && market.Of(sought).Price <= g.Dearest && !stock.ContainsKey(sought))
                stock.Add(sought, new Ware(sought, 1, store.Printings.Any(_chance, sought, released), false, land == Terms.Black ? _chance.Next(30, 60) : 0));
        return [.. stock.Values];
    }

    /// <summary>Three cards for the block, better than what is in the boats.</summary>
    public IReadOnlyList<Lot> Lots(Random _chance, int grade, Place at)
    {
        var (released, missing) = (at.Released, market.Missing(at));
        var lots = new List<Lot>();
        foreach (var rarity in new[] { 1, 2, 2 })
            if (Enumerable.Range(0, 3).Select(_ => market.Draw(_chance, rarity, released, x => x.Price >= 8 && x.Price <= Market.Grades[grade].Dearest && x.Name != missing && !lots.Exists(l => l.Name == x.Name))).MaxBy(x => x?.Price ?? 0) is { } card)
            {
                var foil = _chance.Next(8) == 0;
                lots.Add(Stalls.PutUp(card.Name, store.Printings.Any(_chance, card.Name, released), foil, market.Worth(card.Name, 0, foil), _chance));
            }
        return [.. lots.OrderBy(x => x.Worth)];
    }

    /// <summary>
    /// Six cards that look a good deal better than they cost. Every other one is just that, and whoever looks closely may see it: so none
    /// is worth more than <see cref="Stalls.Modest"/>, nor so cheap that a good eye would be a living.
    /// </summary>
    public IReadOnlyList<Doubt> Tray(Random _chance, int grade, Place at)
    {
        var (released, missing) = (at.Released, market.Missing(at));
        var tray = new List<Doubt>();
        for (var n = 0; n < 6; n++)
            if (market.Draw(_chance, n < 3 ? 1 : 2, released, x => x.Price >= 6 && x.Price <= Stalls.Modest && x.Name != missing && !tray.Exists(t => t.Name == x.Name)) is { } card)
            {
                var (wear, fake) = (_chance.Next(0, 12), _chance.Next(2) == 0);
                tray.Add(new Doubt(n, card.Name, store.Printings.Any(_chance, card.Name, released), wear, (market.Worth(card.Name, wear, false) * Stalls.Doubtful + 99) / 100, fake, fake ? Fakes.Make(_chance, _chance.Next(1, 3)) : null));
            }
        return tray;
    }

    CardSet Latest(int released) => calendar.Sets[Math.Clamp(released, 0, calendar.Sets.Count - 1)];
    static readonly Recipe Handful = new(2, 1, 0);
    IReadOnlyList<DicePrizeView> Prizes(int released) =>
    [
        new("handful", "a handful: three loose cards", Stalls.Stake((int)Math.Ceiling(Pack.Worth([(Latest(released), Handful)], market)))),
        new("pack", $"a pack of {Latest(released).Name}", Stalls.Stake(Pack.Price(Latest(released), market))),
    ];

    /// <summary>What the mystery slot takes: a little more than what comes out of it is worth.</summary>
    int Mystery(int released) => Math.Max(5, (int)Math.Ceiling(Pack.Worth([(Latest(released), new Recipe(1, 0, 0))], market) * 0.45 + Pack.Worth([(Latest(released), new Recipe(0, 1, 0))], market) * 0.22 + Pack.Worth([(Latest(released), new Recipe(0, 0, 1))], market) * 0.05 + 2));

    static readonly string[] Oddities =
        ["a sandwich. It is still warm, which is worse", "a button, with four holes and a serial number", "a coupon for this slot, expired before you were born", "one glove", "a small card reading \u201cTHINK ABOUT WHAT YOU HAVE DONE\u201d", "a rubber goblin", "a receipt for somebody else\u2019s sandwich", "a key. It fits nothing. It is very proud"];

    public StoreView View(int id, int shop, int? grade = null, int? land = null, int? day = null, IReadOnlyList<int> near = null) => View(Enter(id, shop, grade, land, day, near));

    StoreView View(Open x)
    {
        var all = store.Copies(x.Player.PlayerId);
        var copies = all.Where(c => !c.Stored && market.Worth(c) > 0).ToList();
        var worth = market.Worth(all);
        var slips = x.Terms.Land == Terms.Middle ? Slips(x.Player.PlayerId) : [];
        var paid = Paid(x.Player.PlayerId, x.Shop);
        int Give(Copy c) => Gives(x, c, false, slips, paid);
        ShopCard[] wares = Locked(x, worth) ? [] :
            [.. x.Shelf.Where(c => market.Of(c.Name) is not null).GroupBy(c => (c.Name, c.Set, c.Foil, c.Wear)).Select(c => new ShopCard(c.First().Id, c.Key.Name, c.Count(), x.Asks(Worth(x, c.First())), c.Key.Set, c.Key.Foil, c.Key.Wear, Condition.Of(c.Key.Wear).Name))];
        return new StoreView(x.Shop, x.Grade, x.Terms.Land, Market.Grades[x.Grade].Name, x.Terms.Percent, x.Terms.Taste.Words, wares, copies.ToDictionary(c => c.Id, Give),
            x.Terms.Land == Terms.White ? copies.GroupBy(c => c.Name).Where(c => c.Count() >= 4).SelectMany(c => c).ToDictionary(c => c.Id, c => Gives(x, c, true, slips, paid)) : [],
            Math.Max(1, (int)Math.Ceiling((x.Stocked.AddMinutes(Day) - DateTime.UtcNow).TotalMinutes)), Locked(x, worth) ? Market.Grades[x.Grade].Worth : null,
            // Those to be won aren't for sale.
            [.. Condition.Sleeves.Select((s, kind) => (Of: s, Kind: kind)).Where(s => s.Kind > 0 && s.Of.From == Swag.Shop).Select(s => new SleeveView(s.Kind, s.Of.Name, s.Of.Price, s.Of.Duels))],
            [.. x.Kept.Lots.Select(l => new LotView(l.Name, l.Set, l.Foil, l.Worth, l.Bid, l.Next, l.Leader, l.Won))], [.. x.Kept.Tray.Select(t => new DoubtView(t.Id, t.Name, t.Set, t.Price, t.Wear, t.Flaw))],
            x.Terms.Land == Terms.Red ? new DiceView(Prizes(x.Released), x.Kept.Throw) : null, Slip, x.Terms.Land == Terms.Middle ? Mystery(x.Released) : 0,
            new SignsView(Locked(x, worth) ? new Dictionary<int, Sign>() : Only(wares.Select(c => (c.Id, SignOf(x, x.Shelf.First(s => s.Id == c.Id))))), Only(copies.Select(c => (c.Id, SignOf(x, c, Well(x.Terms, c, slips), paid))))),
            Missed(x, copies, paid), Cabinet(x), Talk(x));
    }

    bool Well(Terms terms, Copy c, IReadOnlyDictionary<int, decimal> slips) => Likes(terms, c.Name) || slips?.TryGetValue(c.Id, out var score) == true && score >= Stalls.Fine;

    int Gives(Open x, Copy c, bool four, IReadOnlyDictionary<int, decimal> slips, IReadOnlyDictionary<int, int> paid)
    {
        var (worth, well) = (market.Here(x.Place, c), four || Well(x.Terms, c, slips));
        return Capped(x.Terms.Land == Terms.Green ? Terms.Counts(worth, well) : Gear.Sells(Terms.Gives(worth, well), worth, x.Does.Sell), c, paid);
    }

    /// <summary>The slips the player has from grading booths, by the copy.</summary>
    public Dictionary<int, decimal> Slips(int id) =>
        store.Together(w => w.Query<(int Copy, decimal Score)>("select s.CopyId, s.Score from WorldSlip s join WorldCopy c on c.CopyId = s.CopyId where s.PlayerId = @id", new { id })).ToDictionary(x => x.Copy, x => x.Score);

    StoreAnswer Answer(int id, int shop) => new(game.Now(id), View(id, shop));
    Open Of(int id, int shop, int? land = null)
    {
        var x = Enter(id, shop);
        return !x.Place.ByTheBook && (land is null || x.Terms.Land == land) ? x : throw new RefusedException("They don\u2019t do that here.");
    }

    public StoreAnswer Buy(int id, int shop, StoreDeal deal)
    {
        var x = Of(id, shop);
        if (x.Terms.Land == Terms.Green)
            throw new RefusedException("I don\u2019t take coins here. Offer me cards for it.");
        if (Locked(x, market.Worth(store.Copies(id))))
            throw new RefusedException("That case is locked.");
        if (!deal.Four)
        {
            var name = x.Shelf.FirstOrDefault(c => c.Id == deal.Ware)?.Name ?? throw new RefusedException("That one is gone.");
            store.Buy(id, shop, name, deal.Ware, deal.Price, c => x.Asks(Worth(x, c)), deal.Where);
            return Answer(id, shop);
        }
        if (x.Terms.Land != Terms.White)
            throw new RefusedException("I sell one card at a time here.");
        store.Together(w =>
        {
            var one = OnShelf(w, id, shop, deal.Ware);
            var since = RegretModule.Last(w, id);
            var four = w.Query<int>("select top 4 WareId from WorldShelf with (updlock) where PlayerId = @id and ShopId = @shop and Name = @Name and [Set] = @Set and Foil = @Foil and Wear = @Wear order by WareId", new { id, shop, one.Name, one.Set, one.Foil, one.Wear });
            if (four.Count < 4)
                throw new RefusedException("There aren\u2019t four of those left.");
            if (x.Four(Worth(x, one)) != deal.Price)
                throw new RefusedException("The price has changed. Have another look.");
            w.Execute("delete WorldShelf where PlayerId = @id and ShopId = @shop and WareId in @four", new { id, shop, four });
            w.Coins(id, -deal.Price);
            List<int> got = [];
            for (var i = 0; i < 4; i++)
            {
                var paid = deal.Price * (i + 1) / 4 - deal.Price * i / 4;
                got.Add(w.Gain(id, new NewCopy(one.Name, "bought", deal.Where, one.Set, one.Foil, one.Wear), shop, -paid));
                Receipts.Write(w, id, got[i], shop, paid);
            }
            w.Deed(id, "bought", one.Name, 4, new { shop, coins = deal.Price, set = one.Set });
            RegretModule.Bought(w, id, shop, since, deal.Price, [.. four.Select(x => one with { Id = x })], got);
        });
        return Answer(id, shop);
    }

    static Shelved OnShelf(Work w, int id, int shop, int? ware) =>
        w.Single<Shelved>("select WareId Id, Name, [Set], Foil, Wear from WorldShelf with (updlock) where PlayerId = @id and ShopId = @shop and WareId = @ware", new { id, shop, ware }) ?? throw new RefusedException("That one is gone.");

    /// <summary>Sells copies of one card. Four or more of it are a set, which the guild halls pay well for.</summary>
    public StoreAnswer Sell(int id, int shop, StoreDeal deal)
    {
        var x = Of(id, shop);
        if (x.Terms.Land == Terms.Green)
            throw new RefusedException("I don\u2019t pay in coins here. Pick a card of mine, and offer yours for it.");
        var which = (deal.Copies ?? []).Distinct().ToList();
        var name = store.Copies(id).FirstOrDefault(c => which.Contains(c.Id))?.Name ?? throw new RefusedException("You haven\u2019t got that.");
        if (market.Of(name) is null)
            throw new RefusedException("No shop buys that card.");
        var slips = x.Terms.Land == Terms.Middle ? Slips(id) : [];
        var paid = Paid(id, shop);
        store.Sell(id, shop, name, which.Count, which, deal.Price, c => Gives(x, c, x.Terms.Land == Terms.White && which.Count >= 4, slips, paid));
        return Answer(id, shop);
    }

    /// <summary>Cards for a card: what is offered must count for at least what is asked. Nothing is given back for the rest.</summary>
    public StoreAnswer Swap(int id, int shop, StoreDeal deal)
    {
        var x = Of(id, shop, Terms.Green);
        if (Locked(x, market.Worth(store.Copies(id))))
            throw new RefusedException("That case is locked.");
        store.Together(w =>
        {
            var one = OnShelf(w, id, shop, deal.Ware);
            var given = Receipts.Offered(w, id, deal.Copies, "One of those cards is a fake. I only swap for real ones.");
            var (asks, paid) = (x.Asks(Worth(x, one)), Receipts.Of(w, id, shop));
            if (given.Sum(c => Gives(x, c, false, null, paid)) < asks)
                throw new RefusedException("Your cards aren\u2019t worth enough for that one yet. Add another.");
            var since = RegretModule.Last(w, id);
            List<int> laid = [];
            foreach (var c in given)
            {
                w.Take(id, c.Id, "swapped", shop);
                laid.Add(w.Scalar<int>("insert WorldShelf (PlayerId, ShopId, Name, [Set], Foil, Wear) output inserted.WareId values (@id, @shop, @Name, @Set, @Foil, @Wear)", new { id, shop, c.Name, c.Set, c.Foil, c.Wear }));
            }
            w.Execute("delete WorldShelf where PlayerId = @id and ShopId = @shop and WareId = @ware", new { id, shop, ware = one.Id });
            var got = w.Gain(id, new NewCopy(one.Name, "swapped", deal.Where, one.Set, one.Foil, one.Wear), shop);
            Receipts.Write(w, id, got, shop, asks);
            w.Deed(id, "swapped", one.Name, 1, new { shop, gave = given.Select(c => c.Name) });
            RegretModule.Swapped(w, id, shop, since, given, laid, one, got);
        });
        return Answer(id, shop);
    }

    public StoreAnswer Sleeve(int id, int shop, Sleeving wanted)
    {
        Of(id, shop);
        game.Sleeve(id, shop, wanted);
        return Answer(id, shop);
    }

    /// <summary>Bids on a lot, or without a bid lets it go.</summary>
    public StoreAnswer Bid(int id, int shop, LotBid bid)
    {
        Of(id, shop, Terms.Blue);
        var said = store.Together(w =>
        {
            var kept = Held(w, id, shop);
            var was = kept.Lots.ElementAtOrDefault(bid.Lot) ?? throw new RefusedException("There is no card for auction there.");
            // One who can't pay doesn't bid.
            if (bid.Bid is { } coins && w.Scalar<int>("select Coins from WorldPlayer where PlayerId = @id", new { id }) < coins)
                throw new RefusedException("You haven\u2019t the coins for it.");
            var (lot, said) = bid.Bid is { } much ? Stalls.Bid(was, much, _chance) : Stalls.Leave(was, _chance);
            if (lot.Won == true)
            {
                w.Coins(id, -lot.Bid);
                Receipts.Write(w, id, w.Gain(id, new NewCopy(lot.Name, "bought", bid.Where, lot.Set, lot.Foil), shop, -lot.Bid), shop, lot.Bid);
                w.Deed(id, "auction", lot.Name, 1, new { shop, coins = lot.Bid, worth = lot.Worth });
            }
            Keep(w, id, shop, kept with { Lots = [.. kept.Lots.Select(x => x == was ? lot : x)] });
            return said;
        });
        return Answer(id, shop) with { Said = said };
    }

    /// <summary>Buys off the doubtful tray, and tells what it was.</summary>
    public StoreAnswer Risk(int id, int shop, StallDeal deal)
    {
        Of(id, shop, Terms.Black);
        var (x, copy) = store.Together(w =>
        {
            var kept = Held(w, id, shop);
            var x = kept.Tray.FirstOrDefault(t => t.Id == deal.Id) ?? throw new RefusedException("That one is gone.");
            w.Coins(id, -x.Price);
            var copy = w.Gain(id, new NewCopy(x.Name, "bought", deal.Where, x.Set, false, x.Wear, x.Fake, Flaw: x.Fake ? x.Flaw ?? Fakes.Make(_chance, 1) : null), shop, -x.Price);
            Receipts.Write(w, id, copy, shop, x.Price);
            w.Deed(id, "risked", x.Name, 1, new { shop, coins = x.Price, fake = x.Fake });
            Keep(w, id, shop, kept with { Tray = [.. kept.Tray.Where(t => t != x)] });
            return (x, copy);
        });
        return Answer(id, shop) with { Fake = x.Fake, Cards = [new WonCard(x.Name, x.Set, false, copy)] };
    }

    /// <summary>Stakes coins on a throw; or with one on the anvil, throws one of the two dice again (0 or 1) or neither, and then the keeper throws.</summary>
    public StoreAnswer Dice(int id, int shop, DiceThrow of)
    {
        var x = Of(id, shop, Terms.Red);
        var (yours, theirs, cards) = store.Together(w =>
        {
            var kept = Held(w, id, shop);
            if (kept.Throw is not { } now)
            {
                var prize = Prizes(x.Released).FirstOrDefault(p => p.Key == of.Prize) ?? throw new RefusedException("That isn\u2019t one of the prizes.");
                w.Coins(id, -prize.Stake);
                Keep(w, id, shop, kept with { Throw = now = new Throw(prize.Key, prize.Stake, Stalls.Dice(_chance)) });
                return (now.Yours, (int[])null, (List<WonCard>)null);
            }
            int[] yours = [.. now.Yours], theirs = Stalls.Dice(_chance);
            if (of.Again is 0 or 1)
                yours[of.Again.Value] = _chance.Next(1, 7);
            var won = Stalls.Wins(yours, theirs);
            var set = Latest(x.Released);
            var cards = !won ? [] : (now.Prize == "pack" ? Pack.Open(set, _chance, market) : Pack.Open([(set, Handful)], _chance, market))
                .Select(c => new WonCard(c.Name, c.Set, c.Foil, w.Gain(id, new NewCopy(c.Name, "won", of.Where, c.Set, c.Foil), shop))).ToList();
            w.Deed(id, "dice", now.Prize, 1, new { shop, won, stake = now.Stake });
            Keep(w, id, shop, kept with { Throw = null });
            return (yours, theirs, cards);
        });
        return Answer(id, shop) with { Yours = yours, Theirs = theirs, Cards = cards, Won = theirs is null ? null : Stalls.Wins(yours, theirs) };
    }

    /// <summary>Has a copy graded. A fake gets no slip, and is told apart.</summary>
    public StoreAnswer Grade(int id, int shop, StallDeal deal)
    {
        Of(id, shop, Terms.Middle);
        var (score, fake) = store.Together(w =>
        {
            var copy = w.Copies(id).FirstOrDefault(c => c.Id == deal.Id && !c.Stored) ?? throw new RefusedException("You haven\u2019t got that.");
            if (w.Scalar<int>("select count(*) from WorldSlip where CopyId = @copy", new { copy = copy.Id }) > 0)
                throw new RefusedException("ALREADY GRADED. THE NUMBER WILL NOT IMPROVE.");
            w.Coins(id, -Slip);
            if (copy.Fake)
                return ((decimal?)null, true);
            var score = Stalls.Score(copy.Wear, _chance);
            w.Execute("insert WorldSlip (CopyId, PlayerId, Score) values (@copy, @id, @score)", new { copy = copy.Id, id, score });
            w.Deed(id, "graded", copy.Name, 1, new { shop, score, copy = copy.Id });
            return (score, false);
        });
        return Answer(id, shop) with { Score = score, Fake = fake };
    }

    /// <summary>A coin or several in the mystery slot: a card, most often a common; or coins; or something else.</summary>
    public StoreAnswer Try(int id, int shop, StallDeal deal)
    {
        var x = Of(id, shop, Terms.Middle);
        var price = Mystery(x.Released);
        var (cards, coins, odd) = store.Together(w =>
        {
            w.Coins(id, -price);
            var luck = _chance.NextDouble();
            if (luck < 0.72)
            {
                var c = Pack.Open([(Latest(x.Released), luck < 0.45 ? new Recipe(1, 0, 0) : luck < 0.67 ? new Recipe(0, 1, 0) : new Recipe(0, 0, 1))], _chance, market)[0];
                var copy = w.Gain(id, new NewCopy(c.Name, "bought", deal.Where, c.Set, c.Foil), shop, -price);
                w.Deed(id, "mystery", c.Name, 1, new { shop, coins = price });
                return (Cards: new[] { new WonCard(c.Name, c.Set, c.Foil, copy) }, Coins: (int?)null, Odd: (string)null);
            }
            var back = luck < 0.86 ? _chance.Next(1, price) : 0;
            if (back > 0)
                w.Coins(id, back);
            w.Deed(id, "mystery", null, 1, new { shop, coins = price, back });
            return ([], back > 0 ? back : null, back > 0 ? null : Oddities[_chance.Next(Oddities.Length)]);
        });
        return Answer(id, shop) with { Cards = cards, Coins = coins, Odd = odd };
    }
}
