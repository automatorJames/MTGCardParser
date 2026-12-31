using Dapper;

namespace MTGWorld.Server;

/// <summary>One card on a shop's shelf.</summary>
public sealed record Shelved(int Id, string Name, string Set, bool Foil, int Wear)
{
    public bool Foil { get; init; } = Foil && Condition.Foils;
}

public sealed partial class WorldStore
{
    const string ShelfColumns = "select WareId Id, Name, [Set], Foil, Wear from WorldShelf";

    /// <summary>What a shop has laid out for this player, and when; it is stocked anew by <paramref name="stock"/> if that was too long ago, or never.</summary>
    public (IReadOnlyList<Shelved> Cards, DateTime Stocked) Shop(int player, int shop, int grade, TimeSpan lasts, Func<IReadOnlyList<Ware>> stock) => Together(w =>
    {
        Move(w, player);
        var when = w.Single<DateTime?>("select Stocked from WorldShop with (updlock, holdlock) where PlayerId = @player and ShopId = @shop", new { player, shop });
        if (when is null || DateTime.UtcNow - when > lasts)
        {
            w.Execute("delete WorldShop where PlayerId = @player and ShopId = @shop", new { player, shop });
            when = w.Scalar<DateTime>("insert WorldShop (PlayerId, ShopId, Grade, Stocked) output inserted.Stocked values (@player, @shop, @grade, sysutcdatetime())", new { player, shop, grade });
            w.Execute("insert WorldShelf (PlayerId, ShopId, Name, [Set], Foil, Wear) values (@player, @shop, @Name, @Set, @Foil, @Wear)",
                stock().SelectMany(x => Enumerable.Repeat(new { player, shop, x.Name, x.Set, x.Foil, x.Wear }, x.Count)));
        }
        return (w.Query<Shelved>(ShelfColumns + " where PlayerId = @player and ShopId = @shop order by WareId", new { player, shop }), DateTime.SpecifyKind(when.Value, DateTimeKind.Utc));
    });

    /// <summary>What grade a shop the player has been to is, or null for one they haven't.</summary>
    public int? Grade(int player, int shop)
    {
        return Look(db => db.ExecuteScalar<int?>("select convert(int, Grade) from WorldShop where PlayerId = @player and ShopId = @shop", new { player, shop }));
    }

    /// <summary>Buys a card off the shelf: the one of that id, or any of that name at that price.</summary>
    public int Buy(int player, int shop, string name, int? ware, int price, Func<Shelved, int> asks, string where) => Together(w =>
    {
        var there = w.Query<Shelved>(ShelfColumns + " with (updlock) where PlayerId = @player and ShopId = @shop and Name = @name and (@ware is null or WareId = @ware) order by WareId", new { player, shop, name, ware });
        if (there.Count == 0)
            throw new RefusedException("That one is gone.");
        // The price is the one the player saw, or there is no deal.
        if (there.FirstOrDefault(x => asks(x) == price) is not { } one)
            throw new RefusedException("The price has changed. Have another look.");
        var since = RegretModule.Last(w, player);
        w.Execute("delete WorldShelf where PlayerId = @player and ShopId = @shop and WareId = @Id", new { player, shop, one.Id });
        w.Coins(player, -price);
        var id = w.Gain(player, new NewCopy(one.Name, "bought", where, one.Set, one.Foil, one.Wear), shop, -price);
        Receipts.Write(w, player, id, shop, price);
        w.Deed(player, "bought", one.Name, 1, new { shop, coins = price, set = one.Set });
        RegretModule.Bought(w, player, shop, since, price, [one], [id]);
        return id;
    });

    /// <summary>
    /// Sells copies to a shop, which lays them out with the rest: those named, or as many as asked for that will be missed least.
    /// The carried deck keeps as many as it needs, and what was left at an inn isn't at hand.
    /// </summary>
    public void Sell(int player, int shop, string name, int count, IReadOnlyList<int> which, int price, Func<Copy, int> gives) => Together(w =>
    {
        var needed = w.Scalar<int>("select isnull(sum(c.Count), 0) from WorldDeckCard c join WorldPlayer p on p.DeckId = c.DeckId where p.PlayerId = @player and c.Name = @name", new { player, name });
        var owned = w.Copies(player, name).Where(x => !x.Stored).ToList();
        if (owned.Count < count)
            throw new RefusedException("You haven\u2019t that many.");
        if (owned.Count - count < needed)
            throw new RefusedException("Your deck needs it. Take it out of the deck first.");
        var sold = which is { Count: > 0 } ? owned.IntersectBy(which, x => x.Id).ToList() : owned.OrderBy(gives).ThenBy(x => x.Sleeve).ThenByDescending(x => x.Wear).Take(count).ToList();
        if (sold.Count != count)
            throw new RefusedException("You haven\u2019t that many.");
        if (sold.Any(x => x.Fake))
            throw new RefusedException("That card is a fake. No shop will buy it.");
        if (sold.Sum(gives) != price)
            throw new RefusedException("The price has changed. Have another look.");
        if (w.Scalar<int?>("select 1 from WorldShop with (updlock) where PlayerId = @player and ShopId = @shop", new { player, shop }) is null)
            throw new RefusedException("There is no one here to sell to.");
        var since = RegretModule.Last(w, player);
        List<int> wares = [];
        foreach (var x in sold)
        {
            w.Take(player, x.Id, "sold", shop, gives(x));
            wares.Add(w.Scalar<int>("insert WorldShelf (PlayerId, ShopId, Name, [Set], Foil, Wear) output inserted.WareId values (@player, @shop, @Name, @Set, @Foil, @Wear)", new { player, shop, x.Name, x.Set, x.Foil, x.Wear }));
        }
        w.Coins(player, price);
        RegretModule.Sold(w, player, shop, since, price, sold, wares);
        w.Deed(player, "sold", name, count, new { shop, coins = price });
    });
}
