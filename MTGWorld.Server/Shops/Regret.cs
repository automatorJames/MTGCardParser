using System.Text.Json;

namespace MTGWorld.Server;

/// <summary>
/// One deal over a shop's counter, with all it takes to undo it: which copies went over it and which wares of the shop's they are now, which wares
/// came the other way and which copies those are, and how many coins the player got, less than none if they paid. <see cref="Kind"/> is sold, bought
/// or swapped; <see cref="Since"/> the player's last deed before it, and <see cref="Stocked"/> when the shop had last laid out new cards.
/// </summary>
public sealed record Bargain(string Kind, int Shop, DateTime Stocked, long Since, int Coins, IReadOnlyList<Copy> Gave, IReadOnlyList<int> Laid, IReadOnlyList<Shelved> Took, IReadOnlyList<Copy> Got);
/// <summary>What the client is told of the latest, while it can still be undone: what it was, the card, how many of it, and the coins that go back.</summary>
public sealed record BackView(int Shop, string Kind, string Name, int Count, int Price);

/// <summary>
/// "Undo": what was bought, sold or swapped in a shop can be undone, the latest first, for as long as the player deals nowhere else and the shop has
/// laid out nothing new. What was sold comes back the very copies they were, with their wear, sleeves and slips, for just what was paid; and what
/// was bought goes back on the shelf for just what it cost, if it is as it was: not played with, nor needed by the deck, and no page of the album
/// has been paid for since. So nothing is gained by it but peace of mind.
/// </summary>
public sealed class RegretModule(WorldStore store, WorldGame game) : IWorldModule
{
    /// <summary>Under what they are kept (<see cref="Work.State"/>), and how many at the most.</summary>
    public const string At = "bargains";
    public const int Most = 30;
    public string Key => "back";

    /// <summary>The player's last deed so far: asked for before a deal, as that brings deeds of its own.</summary>
    public static long Last(Work w, int player) => w.Scalar<long>("select isnull(max(DeedId), 0) from WorldDeed where PlayerId = @player", new { player });

    static DateTime? Stocked(Work w, int player, int shop) => w.Single<DateTime?>("select Stocked from WorldShop where PlayerId = @player and ShopId = @shop", new { player, shop });

    static List<Bargain> All(Work w, int player) => w.State(player, At) is { } json ? JsonSerializer.Deserialize<List<Bargain>>(json, WorldStore.Json) ?? [] : [];

    static void Keep(Work w, int player, IEnumerable<Bargain> all) => w.Put(player, At, JsonSerializer.Serialize(all, WorldStore.Json));

    public static void Sold(Work w, int player, int shop, long since, int coins, IReadOnlyList<Copy> gave, IReadOnlyList<int> laid) =>
        Remember(w, player, "sold", shop, since, coins, gave, laid, [], []);

    public static void Bought(Work w, int player, int shop, long since, int coins, IReadOnlyList<Shelved> took, IReadOnlyList<int> got) =>
        Remember(w, player, "bought", shop, since, -coins, [], [], took, got);

    public static void Swapped(Work w, int player, int shop, long since, IReadOnlyList<Copy> gave, IReadOnlyList<int> laid, Shelved took, int got) =>
        Remember(w, player, "swapped", shop, since, 0, gave, laid, [took], [got]);

    static void Remember(Work w, int player, string kind, int shop, long since, int coins, IReadOnlyList<Copy> gave, IReadOnlyList<int> laid, IReadOnlyList<Shelved> took, IReadOnlyList<int> got)
    {
        var copies = took.Count > 0 ? w.Copies(player, took[0].Name).IntersectBy(got, x => x.Id).ToList() : [];
        // A basic land is free and no copy, so there would be nothing to give back.
        if (copies.Count != took.Count || Stocked(w, player, shop) is not { } stocked)
        {
            Keep(w, player, []);
            return;
        }
        Keep(w, player, All(w, player).Where(x => x.Shop == shop && x.Stocked == stocked).Append(new(kind, shop, stocked, since, coins, gave, laid, took, copies)).TakeLast(Most));
    }

    /// <summary>Why the latest can't be undone any more, or null if it can.</summary>
    static string Against(Work w, int player, Bargain x)
    {
        if (Stocked(w, player, x.Shop) != x.Stocked)
            return "The shop has laid out new cards since then.";
        if (x.Laid.Count > 0 && w.Scalar<int>("select count(*) from WorldShelf with (updlock) where PlayerId = @player and ShopId = @Shop and WareId in @Laid", new { player, x.Shop, x.Laid }) != x.Laid.Count)
            return "That one is gone.";
        if (x.Got.Count == 0)
            return null;
        var owned = w.Copies(player, x.Got[0].Name);
        // Only as it was: neither played with, sleeved, stored nor sold.
        if (x.Got.Any(c => !owned.Contains(c)))
            return "It isn\u2019t as it was when you bought it.";
        if (w.Scalar<int>("select count(*) from WorldDeed where PlayerId = @player and DeedId > @Since and Kind = 'prize'", new { player, x.Since }) > 0)
            return "You have been paid for a page of your album since then.";
        try { Receipts.Spared(w, player, [.. owned.Where(c => !c.Stored)], x.Got); }
        catch (RefusedException e) { return e.Message; }
        return null;
    }

    public object View(int player) => store.Together(w => All(w, player).LastOrDefault() is { } x && Against(w, player, x) is null
        ? new BackView(x.Shop, x.Kind, (x.Took.FirstOrDefault()?.Name ?? x.Gave[0].Name), Math.Max(x.Took.Count, x.Kind == "sold" ? x.Gave.Count : 1), Math.Abs(x.Coins)) : null);

    public PlayerView Back(int player, int shop)
    {
        store.Together(w =>
        {
            var all = All(w, player);
            if (all.LastOrDefault() is not { } x || x.Shop != shop)
                throw new RefusedException("There is nothing to undo here.");
            if (Against(w, player, x) is { } against)
                throw new RefusedException(against);
            w.Coins(player, -x.Coins);
            foreach (var c in x.Got)
            {
                w.Take(player, c.Id, "back", shop, -x.Coins / x.Got.Count);
                w.Execute("delete WorldReceipt where PlayerId = @player and CopyId = @Id", new { player, c.Id });
            }
            if (x.Laid.Count > 0)
                w.Execute("delete WorldShelf where PlayerId = @player and ShopId = @shop and WareId in @Laid", new { player, shop, x.Laid });
            // Each goes back as the very ware or copy it was, as an earlier deal may speak of it by its number.
            foreach (var c in x.Took)
                w.Execute("""
                    set identity_insert WorldShelf on;
                    insert WorldShelf (WareId, PlayerId, ShopId, Name, [Set], Foil, Wear) values (@Id, @player, @shop, @Name, @Set, @Foil, @Wear);
                    set identity_insert WorldShelf off;
                    """, new { player, shop, c.Id, c.Name, c.Set, c.Foil, c.Wear });
            foreach (var c in x.Gave)
                w.Execute("""
                    set identity_insert WorldCopy on;
                    insert WorldCopy (CopyId, PlayerId, Name, [Set], Foil, Fake, Flaw, Wear, Stored, Sleeve, SleeveLeft, Got, How, [From], Played, Won)
                    values (@Id, @player, @Name, @Set, @Foil, @Fake, @Flaw, @Wear, @Stored, @Sleeve, @SleeveLeft, cast(@Got as datetime2), @How, @From, @Played, @Won);
                    set identity_insert WorldCopy off;
                    """, new { player, c.Id, c.Name, c.Set, c.Foil, c.Fake, c.Flaw, c.Wear, c.Stored, c.Sleeve, c.SleeveLeft, Got = c.Got.ToString("yyyy-MM-ddTHH:mm:ss.fffffff"), c.How, c.From, c.Played, c.Won });
            foreach (var pile in x.Gave.GroupBy(c => c.Name))
                w.Note(player, "back", shop, pile.Key, pile.Count(), x.Got.Count > 0 ? 0 : -x.Coins);
            Keep(w, player, all.Take(all.Count - 1));
        });
        return game.Now(player);
    }

    public void Map(RouteGroupBuilder world) => world.MapPost("/players/{id:int}/shops/{shop:int}/back", (int id, int shop) => Back(id, shop));
}
