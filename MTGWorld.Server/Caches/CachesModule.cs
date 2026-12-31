namespace MTGWorld.Server;

/// <summary>A hiding place that has been opened: which one, and how what was in it came there, in the words of the world it is in.</summary>
public sealed record Opening(string Id, string From);

/// <summary>What was in it. <see cref="Cards"/> is empty if it had been emptied before; <see cref="Swag"/> is the key of a sleeve, a mat or the like, or null.</summary>
public sealed record CacheView(IReadOnlyList<CacheCard> Cards, int Coins, string Swag, PlayerView Player);
public sealed record CacheCard(string Name, int Copy, bool Foil);

/// <summary>What there is to be in one, before it is anybody's.</summary>
public sealed record Hidden(IReadOnlyList<NewCopy> Cards, int Coins, bool Swag);

/// <summary>
/// Cards that somebody hid out in the land. Where one is and what there is to notice of it is the client's (src/world/nooks/hides.ts), and whose it was
/// (stories.ts); how many there are, and what is in each, is settled here, once to a game. They go by their set and their number, 0/12, and those in a
/// nook by its key, nook/whale.
/// </summary>
public sealed class CachesModule(WorldStore store, WorldGame game, Market market, ICalendar calendar, Printings printings) : IWorldModule
{
    /// <summary>How many lie in the open of a new world, and how many more are hidden with each set; and the nooks, each of which has one. The client has the same.</summary>
    public const int First = 20, More = 2;
    public static readonly string[] Nooks = ["statues", "letters", "crabs", "moonpool", "grotto", "hollow", "tinman", "whale", "picnic", "camp"];

    /// <summary>How likely there is a second card, and a third; that a card is one the player lacks, where that can be had; a foil; something to play with; and that what was hidden with a set is of it.</summary>
    public const double Second = 0.3, Third = 0.08, Leans = 0.7, Foil = 1 / 14.0, Swagged = 0.1, Own = 0.8;

    public string Key => "caches";
    public object View(int player) => store.Together(w => new { taken = w.Query<string>("select Place from WorldFound where PlayerId = @player and Place like 'cache/%'", new { player }).Select(x => x[6..]).ToList() });
    public void Map(RouteGroupBuilder world) => world.MapPost("/players/{id:int}/caches", (int id, Opening body) => Open(id, body, Random.Shared));

    /// <summary>With which set one was hidden, or null if there is none of that name.</summary>
    public static int? Since(string id)
    {
        if (id?.Split('/') is not [var of, var which])
            return null;
        if (of == "nook")
            return Nooks.Contains(which) ? 0 : null;
        return int.TryParse(of, out var set) && int.TryParse(which, out var n) && set >= 0 && n >= 0 && n < (set == 0 ? First : More) && $"{set}/{n}" == id ? set : null;
    }

    /// <summary>What is in one: a card, or two, or three, the first the best of them, old and handled; and what else was in the tin.</summary>
    public Hidden Draw(Random chance, string id, int released, string from, IReadOnlySet<string> has)
    {
        var (since, nook) = (Since(id) ?? 0, id.StartsWith("nook/"));
        var many = chance.NextDouble() is var luck && luck < Third ? 3 : luck < Second ? 2 : 1;
        var cards = new List<NewCopy>();
        for (var n = 0; n < many; n++)
        {
            var roll = chance.NextDouble();
            var rarity = n > 0 ? (roll < 0.75 ? 0 : 1) : nook ? (roll < 0.6 ? 1 : 2) : roll < 0.36 ? 0 : roll < 0.84 ? 1 : 2;
            var own = n == 0 && since > 0 && chance.NextDouble() < Own;
            var lacks = chance.NextDouble() < Leans;
            bool Fits(string name) => cards.All(c => c.Name != name) && (!own || calendar.SetsOf(name).Any(s => s.Index == since));
            var card = (lacks ? market.Draw(chance, rarity, released, x => x.Price < Market.Precious && Fits(x.Name) && !has.Contains(x.Name)) : null) ?? market.Draw(chance, rarity, released, x => x.Price < Market.Precious && Fits(x.Name));
            if (card is not null)
                cards.Add(new NewCopy(card.Name, "found", from, own ? calendar.Sets[since].Code : printings.Any(chance, card.Name, released), n == 0 && Condition.IsFoil(chance, Foil), chance.Next(5, 40)));
        }
        return new(cards, nook ? chance.Next(7, 15) : chance.Next(2, 8), chance.NextDouble() < Swagged);
    }

    public CacheView Open(int player, Opening body, Random chance)
    {
        if (Since(body?.Id) is not { } since)
            throw new RefusedException("There is nothing hidden there.");
        if (store.Player(player) is null)
            throw new RefusedException("There is no such game.");
        var from = body.From is { Length: > 0 and <= 100 } said ? said : "a hiding place";
        var (cards, coins, swag) = store.Together(w =>
        {
            var released = w.Released(player);
            if (since > released)
                throw new RefusedException("There is nothing hidden there yet.");
            var place = $"cache/{body.Id}";
            if (w.Execute("insert WorldFound (PlayerId, Place, At) select @player, @place, sysutcdatetime() where not exists (select 1 from WorldFound with (updlock, holdlock) where PlayerId = @player and Place = @place)", new { player, place }) == 0)
                return ([], 0, null);
            var hoard = Draw(chance, body.Id, released, from, w.Copies(player).Select(x => x.Name).ToHashSet());
            var got = hoard.Cards.Select(x => new CacheCard(x.Name, w.Gain(player, x), x.Foil)).ToList();
            w.Coins(player, hoard.Coins);
            w.Note(player, "cache", null, null, 0, hoard.Coins);
            if (got.Count > 0)
                w.Deed(player, "found", got[0].Name, 1, new { place, coins = hoard.Coins });
            return (got, hoard.Coins, hoard.Swag ? Things.Prize(w, player, Swag.Shop, chance) : null);
        });
        return new(cards, coins, swag, game.Now(player));
    }
}
