using MTGDuel.Server.Cards;

namespace MTGWorld.Server;

/// <summary>The stores of the lands as a part of the game's server. The client is told of every slip a grading booth has given.</summary>
public sealed class StoresModule(WorldStore store, WorldGame game, Market market, CardPool pool, Calendar calendar) : IWorldModule
{
    public Stores Stores { get; } = new(store, game, market, pool, calendar);

    public string Key => "stores";
    public string Tables => Stores.Tables + Receipts.Tables;
    public object View(int player) => Stores.Slips(player) is { Count: > 0 } slips ? new { slips } : null;

    public void Map(RouteGroupBuilder world)
    {
        var one = world.MapGroup("/players/{id:int}/stores/{shop:int}");
        one.MapGet("", (int id, int shop, int? grade, int? land, int? day, int[] near) => Stores.View(id, shop, grade, land, day, near));
        one.MapPost("/missing", (int id, int shop, StallDeal body) => Stores.Favor(id, shop, body));
        one.MapPost("/cabinet", (int id, int shop, StoreDeal body) => Stores.Unlock(id, shop, body));
        one.MapPost("/buy", (int id, int shop, StoreDeal body) => Stores.Buy(id, shop, body));
        one.MapPost("/sell", (int id, int shop, StoreDeal body) => Stores.Sell(id, shop, body));
        one.MapPost("/swap", (int id, int shop, StoreDeal body) => Stores.Swap(id, shop, body));
        one.MapPost("/sleeves", (int id, int shop, Sleeving body) => Stores.Sleeve(id, shop, body));
        one.MapPost("/bid", (int id, int shop, LotBid body) => Stores.Bid(id, shop, body));
        one.MapPost("/tray", (int id, int shop, StallDeal body) => Stores.Risk(id, shop, body));
        one.MapPost("/dice", (int id, int shop, DiceThrow body) => Stores.Dice(id, shop, body));
        one.MapPost("/grade", (int id, int shop, StallDeal body) => Stores.Grade(id, shop, body));
        one.MapPost("/mystery", (int id, int shop, StallDeal body) => Stores.Try(id, shop, body));
    }
}

/// <summary>A night at an inn: what a room costs, and whether there was only hay.</summary>
public sealed record Slept(PlayerView Player, bool Hay);
public sealed record Bed(string Where);

/// <summary>Rooms at the inns. Whoever hasn't the coins sleeps in the hay, for nothing.</summary>
public sealed class InnModule(WorldStore store, WorldGame game) : IWorldModule
{
    public const int Room = 5;
    public string Key => "inn";

    public Slept Sleep(int id, string where)
    {
        var hay = store.Together(w =>
        {
            var coins = w.Single<int?>("select Coins from WorldPlayer with (updlock) where PlayerId = @id", new { id }) ?? throw new RefusedException("There is no such game.");
            if (coins >= Room)
                w.Coins(id, -Room);
            // The stores fill their shelves while one sleeps, as they do on any new day.
            w.Execute("delete WorldShop where PlayerId = @id", new { id });
            w.Deed(id, "slept", where is { Length: > 100 } ? where[..100] : where, 1, new { hay = coins < Room });
            return coins < Room;
        });
        return new Slept(game.Now(id), hay);
    }

    public void Map(RouteGroupBuilder world) => world.MapPost("/players/{id:int}/inn", (int id, Bed body) => Sleep(id, body.Where));
}
