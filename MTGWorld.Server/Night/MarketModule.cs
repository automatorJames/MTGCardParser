using System.Text.Json;

namespace MTGWorld.Server;

/// <summary>Something on a stall of the night market. A flaw is shown with it, as with any copy, so that a careful eye has its chance; Whose is the robber who brought it in.</summary>
public sealed record MarketWare(int Id, string Name, string Set, bool Foil, int Wear, string Grade, int Price, string Flaw = null, string Whose = null);

/// <summary>A copy of the player's that the one who was never here would take: because it isn't real, or because no honest store wants to look at it.</summary>
public sealed record Unwanted(int Copy, bool Fake, int Coins);

/// <summary>A piece of swag that is sold nowhere else.</summary>
public sealed record MarketOdd(string Key, string Kind, int Price);

public sealed record MarketView(int Night, IReadOnlyList<Pawned> Own, IReadOnlyList<MarketWare> Pawned, IReadOnlyList<MarketWare> Doubtful, IReadOnlyList<Unwanted> Wanted, IReadOnlyList<MarketOdd> Odd, int Soup);

/// <summary>What came of a deal: the market and the player as they are now, and whether what was bought was a fake.</summary>
public sealed record MarketAnswer(PlayerView Player, MarketView Market, bool? Fake = null, int Coins = 0);

/// <summary>What is dealt for: a ware, a taken card or a copy by its number, or a piece of swag by its key.</summary>
public sealed record MarketDeal(int Id = 0, string Key = null);

/// <summary>
/// The night market, which stands by some town on some nights (the client says when, src/world/systems/market.ts): a pawnbroker with what
/// robbers got from the player and from others, a seller of doubtful cards, somebody who buys what no store does, and a stall of
/// things that are sold nowhere else. What is on the stalls is drawn once for a night.
/// </summary>
public sealed class MarketModule(WorldStore store, WorldGame game, Market market, NightModule night) : IWorldModule
{
    /// <summary>
    /// What the pawnbroker asks for other people's cards, in hundredths of their worth: less than any store, and yet more than the best of
    /// them gives, or one could carry them from here to there for a living.
    /// </summary>
    public const int Cheap = Terms.Best + 8;
    /// <summary>What a doubtful card costs, real or not, in hundredths of what it would be worth: about every other one is.</summary>
    public const int Doubtful = 48;
    public const int Pledges = 6, Doubts = 8, Oddities = 3;
    /// <summary>No doubtful card pretends to be worth more than this, or a good eye would be a living.</summary>
    public const int Modest = 90;
    /// <summary>What a fake fetches at the most, which is less than one costs to make (<see cref="Fakes.Costs"/>).</summary>
    public const int Paper = 15;
    public const int Soup = 3;

    readonly Random _chance = Random.Shared;

    public string Key => "market";

    public string Tables => """
        if object_id('WorldNightMarket') is null create table WorldNightMarket (
            PlayerId int not null constraint FK_WorldNightMarket_Player references WorldPlayer on delete cascade, Night int not null, Stock nvarchar(max) not null,
            constraint PK_WorldNightMarket primary key (PlayerId));
        """;

    sealed record Row(int Night, string Stock);
    public sealed record Stock(IReadOnlyList<MarketWare> Pawned, IReadOnlyList<MarketWare> Doubtful, IReadOnlyList<string> Odd);

    public void Map(RouteGroupBuilder world)
    {
        var mine = world.MapGroup("/players/{id:int}/market/{night:int}");
        mine.MapGet("", (int id, int night) => Look(id, night));
        mine.MapPost("/redeem", (int id, int night, MarketDeal body) => Redeem(id, night, body.Id));
        mine.MapPost("/pawned", (int id, int night, MarketDeal body) => Buy(id, night, body.Id, false));
        mine.MapPost("/doubtful", (int id, int night, MarketDeal body) => Buy(id, night, body.Id, true));
        mine.MapPost("/unwanted", (int id, int night, MarketDeal body) => Sell(id, night, body.Id));
        mine.MapPost("/odd", (int id, int night, MarketDeal body) => Odd(id, night, body.Key));
        mine.MapPost("/soup", (int id, int night) => Eat(id));
    }

    static int Share(int worth, int percent) => Math.Max(2, (worth * percent + 99) / 100);

    /// <summary>What a copy fetches that no store wants, or 0 for one that any would take: "too clean".</summary>
    public int Fetches(Copy x) => x.Fake ? Math.Clamp(market.Seems(x) * 4 / 100, 1, Paper) : x.Wear >= Condition.Ragged ? Terms.Gives(market.Worth(x), true) : 0;

    /// <summary>What is on the stalls on a night. A night that is over never comes back, so an older one is as the latest.</summary>
    (int Night, Stock Stock) Laid(Work w, int player, int night)
    {
        const string Sql = "select Night, Stock from WorldNightMarket with (updlock, holdlock) where PlayerId = @player";
        var row = w.Single<Row>(Sql, new { player });
        if (row?.Night >= night)
            return (row.Night, JsonSerializer.Deserialize<Stock>(row.Stock, WorldStore.Json));
        var stock = Draw(_chance, w.Released(player), [.. w.Query<string>("select [Key] from WorldSwag where PlayerId = @player and Count > 0", new { player })]);
        Lay(w, player, night, stock, row is null);
        return (night, stock);
    }

    static void Lay(Work w, int player, int night, Stock stock, bool first = false) =>
        w.Execute(first ? "insert WorldNightMarket (PlayerId, Night, Stock) values (@player, @night, @json)" : "update WorldNightMarket set Night = @night, Stock = @json where PlayerId = @player", new { player, night, json = JsonSerializer.Serialize(stock, WorldStore.Json) });

    /// <summary>What is brought to the stalls for a night.</summary>
    public Stock Draw(Random _chance, int released, HashSet<string> had)
    {
        var there = new HashSet<string>();
        List<MarketWare> Wares(int count, int dearest, Func<int, int> rarity, Func<string, string, bool, int, int, MarketWare> make)
        {
            var wares = new List<MarketWare>();
            for (var n = 0; n < count; n++)
                if (market.Draw(_chance, rarity(n), released, x => x.Price <= dearest && !there.Contains(x.Name)) is { } card && there.Add(card.Name))
                    wares.Add(make(card.Name, store.Printings.Any(_chance, card.Name, released), Condition.IsFoil(_chance), Condition.Worn(_chance, "used"), n));
            return wares;
        }
        var robbers = NightModule.Robbers.Keys.ToArray();
        _chance.Shuffle(robbers);
        // Robbers take nothing dear, so there is nothing dear here.
        var pawned = Wares(Pledges, NightModule.Dearest, n => n / 2, (name, set, foil, wear, n) => new(n, name, set, foil, wear, Condition.Of(wear).Name, Share(market.Worth(name, wear, foil), Cheap), Whose: robbers[n % robbers.Length]));
        var doubtful = Wares(Doubts, Modest, n => 1 + n % 2, (name, set, _, wear, n) =>
            new(n, name, set, false, wear / 3, Condition.Of(wear / 3).Name, Share(market.Worth(name, wear / 3, false), Doubtful), _chance.Next(2) == 0 ? Fakes.Make(_chance, _chance.Next(1, 3)) : null));
        // The mat that shows this very market is always there for whoever hasn't got it.
        var odd = Swag.All.Where(x => x.From == Swag.Night && (x.Kind == "sleeves" || !had.Contains(x.Key))).Select(x => x.Key).ToArray();
        _chance.Shuffle(odd);
        return new(pawned, doubtful, [.. odd.OrderBy(x => x != "matMarket").Take(Oddities)]);
    }

    MarketView View(Work w, int player, int night, Stock stock) => new(night, null, stock.Pawned, stock.Doubtful,
        [.. w.Copies(player, hold: false).Where(x => !x.Stored && Fetches(x) > 0).Select(x => new Unwanted(x.Id, x.Fake, Fetches(x))).OrderByDescending(x => x.Coins)],
        [.. stock.Odd.Select(Swag.Of).Where(x => x is not null).Select(x => new MarketOdd(x.Key, x.Kind, x.Price))], Soup);

    public MarketView Look(int player, int on)
    {
        if (store.Player(player) is null)
            throw new RefusedException("There is no such game.");
        return store.Together(w => { var (now, stock) = Laid(w, player, on); return View(w, player, now, stock); }) with { Own = night.AllPawned(player) };
    }

    MarketAnswer Answer(int player, int on, bool? fake = null, int coins = 0) => new(game.Now(player), Look(player, on), fake, coins);

    /// <summary>Buys one's own card back.</summary>
    public MarketAnswer Redeem(int player, int on, int taken)
    {
        night.Redeem(player, taken);
        return Answer(player, on);
    }

    /// <summary>Buys somebody else's card, or a doubtful one, and tells what that was.</summary>
    public MarketAnswer Buy(int player, int on, int id, bool doubtful)
    {
        var ware = store.Together(w =>
        {
            var (now, stock) = Laid(w, player, on);
            var all = doubtful ? stock.Doubtful : stock.Pawned;
            var x = all.FirstOrDefault(x => x.Id == id) ?? throw new RefusedException("Somebody has bought it already.");
            w.Coins(player, -x.Price);
            w.Gain(player, new NewCopy(x.Name, "bought", "the night market", x.Set, x.Foil, x.Wear, x.Flaw is not null, x.Flaw), null, -x.Price);
            // The paper tells of what is bought in the open, and not of this.
            w.Deed(player, "late", x.Name, 1, new { coins = x.Price, fake = x.Flaw is not null, doubtful });
            IReadOnlyList<MarketWare> left = [.. all.Where(y => y != x)];
            Lay(w, player, now, doubtful ? stock with { Doubtful = left } : stock with { Pawned = left });
            return x;
        });
        return Answer(player, on, doubtful ? ware.Flaw is not null : null);
    }

    /// <summary>Sells a copy that no store wants.</summary>
    public MarketAnswer Sell(int player, int on, int copy)
    {
        var coins = store.Together(w =>
        {
            var owned = w.Copies(player).Where(x => !x.Stored).ToList();
            var x = owned.Find(x => x.Id == copy) ?? throw new RefusedException("You haven\u2019t got it on you.");
            var fetches = Fetches(x);
            if (fetches == 0)
                throw new RefusedException("I don\u2019t buy good cards. Bring me fakes and ruined ones, the ones no shop will take.");
            var needed = w.Scalar<int>("select isnull(sum(c.Count), 0) from WorldDeckCard c join WorldPlayer p on p.DeckId = c.DeckId where p.PlayerId = @player and c.Name = @Name", new { player, x.Name });
            if (owned.Count(c => c.Name == x.Name) - 1 < needed)
                throw new RefusedException($"Your deck needs {x.Name}. Take it out of the deck first.");
            w.Take(player, x.Id, "fenced", null, fetches);
            w.Coins(player, fetches);
            w.Deed(player, "fenced", x.Name, 1, new { coins = fetches, fake = x.Fake });
            return fetches;
        });
        return Answer(player, on, coins: coins);
    }

    public MarketAnswer Odd(int player, int on, string key)
    {
        store.Together(w =>
        {
            var (now, stock) = Laid(w, player, on);
            if (!stock.Odd.Contains(key) || Swag.Of(key) is not { } item)
                throw new RefusedException("That one has been sold already.");
            w.Coins(player, -item.Price);
            w.Note(player, "swag", null, key, 1, -item.Price);
            Things.Give(w, player, key);
            Lay(w, player, now, stock with { Odd = [.. stock.Odd.Where(x => x != key)] });
        });
        return Answer(player, on);
    }

    /// <summary>A bowl of soup, for three coins or for whatever there is.</summary>
    public BillView Eat(int player)
    {
        var paid = store.Together(w =>
        {
            var cost = Math.Min(Soup, w.Scalar<int>("select Coins from WorldPlayer with (updlock) where PlayerId = @player", new { player }));
            if (cost > 0)
            {
                w.Coins(player, -cost);
                w.Note(player, "soup", null, null, 0, -cost);
            }
            w.Deed(player, "soup", null, 1, new { coins = cost });
            return cost;
        });
        return new(paid, game.Now(player));
    }
}
