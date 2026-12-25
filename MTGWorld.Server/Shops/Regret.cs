using System.Text.Json;

namespace MTGWorld.Server;

/// <summary>The last thing the player sold: which copies, where, for how much in all, and which wares of the shop's they are now.</summary>
public sealed record Sale(int Shop, int Price, IReadOnlyList<Copy> Copies, IReadOnlyList<int> Wares);
/// <summary>What the client is told of it, while it can still be undone.</summary>
public sealed record BackView(int Shop, string Name, int Count, int Price);

/// <summary>
/// "Buy it back": the last sale can be undone for just what was paid, for as long as the cards lie in that shop. They come back the very
/// copies they were, with their wear, sleeves and slips, so that nothing is gained by it but peace of mind.
/// </summary>
public sealed class RegretModule(WorldStore store, WorldGame game) : IWorldModule
{
    /// <summary>Under what it is kept (<see cref="Work.State"/>).</summary>
    public const string At = "sale";
    public string Key => "back";

    public static void Remember(Work w, int player, Sale sale) => w.Put(player, At, JsonSerializer.Serialize(sale, WorldStore.Json));

    /// <summary>The last sale, if all of it is still on the shelf.</summary>
    static Sale Last(Work w, int player, bool take = false) =>
        w.State(player, At) is { } json && JsonSerializer.Deserialize<Sale>(json, WorldStore.Json) is { Wares.Count: > 0 } x
            && w.Scalar<int>($"select count(*) from WorldShelf {(take ? "with (updlock) " : "")}where PlayerId = @player and ShopId = @Shop and WareId in @Wares", new { player, x.Shop, x.Wares }) == x.Wares.Count ? x : null;

    public object View(int player) => store.Together(w => Last(w, player)) is { } x ? new BackView(x.Shop, x.Copies[0].Name, x.Copies.Count, x.Price) : null;

    public PlayerView Back(int player, int shop)
    {
        store.Together(w =>
        {
            if (Last(w, player, true) is not { } x || x.Shop != shop)
                throw new RefusedException("That one is gone.");
            w.Coins(player, -x.Price);
            w.Execute("delete WorldShelf where PlayerId = @player and ShopId = @shop and WareId in @Wares", new { player, shop, x.Wares });
            foreach (var c in x.Copies)
                w.Execute("""
                    set identity_insert WorldCopy on;
                    insert WorldCopy (CopyId, PlayerId, Name, [Set], Foil, Fake, Flaw, Wear, Stored, Sleeve, SleeveLeft, Got, How, [From], Played, Won)
                    values (@Id, @player, @Name, @Set, @Foil, @Fake, @Flaw, @Wear, @Stored, @Sleeve, @SleeveLeft, cast(@Got as datetime2), @How, @From, @Played, @Won);
                    set identity_insert WorldCopy off;
                    """, new { player, c.Id, c.Name, c.Set, c.Foil, c.Fake, c.Flaw, c.Wear, c.Stored, c.Sleeve, c.SleeveLeft, Got = c.Got.ToString("yyyy-MM-ddTHH:mm:ss.fffffff"), c.How, c.From, c.Played, c.Won });
            w.Note(player, "back", shop, x.Copies[0].Name, x.Copies.Count, -x.Price);
            w.Put(player, At, "null");
        });
        return game.Now(player);
    }

    public void Map(RouteGroupBuilder world) => world.MapPost("/players/{id:int}/shops/{shop:int}/back", (int id, int shop) => Back(id, shop));
}
