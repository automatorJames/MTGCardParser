using System.Text.Json;

namespace MTGWorld.Server;

/// <summary>The one card a player is looking for: for which set's pocket, and since which of the game's days.</summary>
public sealed record Wish(string Name, string Set, int Day = 0);

/// <summary>What the page is told: the wish there is, or the last that came true, with the copy it came true with.</summary>
public sealed record WishView(string Name, string Set, int? Copy);

/// <summary>What is pinned: a card and the code of its set, on one of the game's days; or without a name, nothing any more.</summary>
public sealed record WishBody(string Name, string Set, int Day);

/// <summary>Where the card is to be had just now, as a crier would know: a town nearby by its number, or null.</summary>
public sealed record WordView(int? Town);

/// <summary>
/// One wish at a time. A card that is missing in the album may be pinned, and the world leans toward it a little: from the next
/// day on it turns up for its usual price in one of a few towns, another one every few days; one shiny creature in three has it
/// to lose, and one torn map in three leads to it. The most precious cards come only a sixth as often to a shop, as they do anyway,
/// and not at all by the other ways.
/// </summary>
public sealed class WishModule(WorldStore store, WorldGame game, Calendar calendar, Market market) : IWorldModule
{
    /// <summary>In one of so many towns it is to be had, for so many days on end; and one in so many shiny creatures and torn maps go by it.</summary>
    public const int Towns = 4, Days = 3, Others = 3;
    const string Pinned = "wish", Granted = "wish-granted";

    public string Key => "wish";

    public void Map(RouteGroupBuilder world)
    {
        world.MapPost("/players/{id:int}/wish", (int id, WishBody body) => Pin(id, body));
        world.MapGet("/players/{id:int}/wish/word", (int id, int day, int[] near) => Word(id, day, near));
    }

    public PlayerView Pin(int player, WishBody body)
    {
        store.Together(w =>
        {
            if (body.Name is null)
            {
                w.Put(player, Pinned, "null");
                return;
            }
            var set = calendar.Set(body.Set);
            if (set is null || set.Index > w.Released(player) || calendar.RarityIn(body.Name, set.Code) is null)
                throw new RefusedException("There is no such pocket.");
            w.Put(player, Pinned, JsonSerializer.Serialize(new Wish(body.Name, set.Code, Math.Max(0, body.Day)), WorldStore.Json));
        });
        return game.Now(player);
    }

    /// <summary>What the player wishes for, or null.</summary>
    public static Wish Of(Work w, int player) => Read<Wish>(w, player, Pinned);

    static T Read<T>(Work w, int player, string key) where T : class
    {
        var json = w.Scalar<string>("select Json from WorldState where PlayerId = @player and [Key] = @key", new { player, key });
        try { return json is null ? null : JsonSerializer.Deserialize<T>(json, WorldStore.Json); }
        catch (JsonException) { return null; }
    }

    public object View(int player) => store.Together(w => Of(w, player) is { } x ? new WishView(x.Name, x.Set, null) : Read<WishView>(w, player, Granted));

    /// <summary>A card came. If it is the one, the pin comes out.</summary>
    public void With(Work w, Deed deed)
    {
        // Nobody can have what isn't out yet, once the calendar has been put back.
        if (deed.Kind == "turned" && Of(w, deed.Player) is { } pinned && calendar.IndexOf(pinned.Set) > w.Released(deed.Player))
            w.Put(deed.Player, Pinned, "null");
        if (deed.Kind != "card" || Of(w, deed.Player) is not { } wish || wish.Name != deed.Subject || calendar.IndexOf(deed.Get<string>("set")) != calendar.IndexOf(wish.Set))
            return;
        w.Put(deed.Player, Pinned, "null");
        w.Put(deed.Player, Granted, JsonSerializer.Serialize(new WishView(wish.Name, wish.Set, deed.Get<int?>("copy")), WorldStore.Json));
        w.Deed(deed.Player, "wished", wish.Name, 1, new { set = wish.Set, how = deed.Get<string>("how") });
    }

    /// <summary>
    /// Whether a town has what is wished for. Word takes a night to get round, so that it is one wish a day at the most; and nobody
    /// sells the very card they are missing themselves.
    /// </summary>
    public static bool Lies(Market market, Place at, Wish wish)
    {
        if (wish is null || at.ByTheBook || at.Day <= wish.Day || market.Of(wish.Name) is not { Price: > 0 } card || market.Missing(at) == wish.Name)
            return false;
        var luck = at.Luck(11, Days);
        return luck.Next(Towns) == 0 && (card.Price < Market.Precious || luck.Next(Market.Seldom) == 0);
    }

    /// <summary>Lays what is wished for on a store's shelf if it is there and doesn't lie there already. Whether it did.</summary>
    public static bool Lay(Work w, Market market, int player, Place at)
    {
        var wish = Of(w, player);
        return Lies(market, at, wish) && w.Execute("""
            insert WorldShelf (PlayerId, ShopId, Name, [Set], Foil, Wear) select @player, @shop, @Name, @Set, 0, 0
            where not exists (select 1 from WorldShelf with (updlock, holdlock) where PlayerId = @player and ShopId = @shop and Name = @Name and [Set] = @Set)
            """, new { player, shop = at.Town, wish.Name, wish.Set }) > 0;
    }

    /// <summary>Which of some towns has it, or null.</summary>
    public static int? Where(Market market, Place at, IEnumerable<int> towns, Wish wish) => (towns ?? []).Select(x => (int?)x).FirstOrDefault(x => Lies(market, at with { Town = x.Value }, wish));

    /// <summary>What the crier knows. The towns are those of a land with stores of its own, by their numbers.</summary>
    public WordView Word(int player, int day, int[] near)
    {
        var seed = (store.Player(player) ?? throw new RefusedException("There is no such game.")).Seed;
        // Which land a town is in makes no difference to its luck, so long as it has a store.
        return store.Together(w => new WordView(Where(market, new Place(seed, 0, 0, day, w.Released(player)), near.Take(12), Of(w, player))));
    }

    /// <summary>What a shiny creature loses or a torn map leads to instead of what it would: the wish, one time in three; null the others.</summary>
    public static Wish Leans(Market market, Wish wish, int seed) =>
        wish is not null && market.Of(wish.Name) is { Price: > 0 and < Market.Precious } && new Random(seed).Next(Others) == 0 ? wish : null;
}
