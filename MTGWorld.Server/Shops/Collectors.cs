using System.Text.Json;
using MTGDuel.Server.Cards;

namespace MTGWorld.Server;

/// <summary>One of the townsfolk who collect: what they are called by (in the client too, src/world/trade/collectors.ts, where their words are), their name, and which copies they are after.</summary>
public sealed record Collector(string Key, string Name, Func<PoolCard, Copy, int, bool> Likes);

/// <summary>A card a collector holds out.</summary>
public sealed record SwapOffer(int Id, string Name, string Set, bool Foil, int Worth)
{
    public bool Foil { get; init; } = Foil && Condition.Foils;
}

/// <summary>
/// A collector as the player finds them: what they hold out today, whether they have swapped today already, how often they ever have, and
/// by id what each of the player's copies that they would like counts for with them. Gift is the present they have just made.
/// </summary>
public sealed record CollectorView(string Key, int Town, int Swaps, bool Done, IReadOnlyList<SwapOffer> Offers, IReadOnlyDictionary<int, int> Counts, SwapOffer Gift = null);
public sealed record SwapDeal(int Offer, IReadOnlyList<int> Copies);
public sealed record Swapped(PlayerView Player, CollectorView Collector);

/// <summary>
/// Swaps with townsfolk who collect something: one a day with each, one of theirs for two to four of what they are after that come to
/// about as much. A fourth copy, and any beyond, counts for more, as that is what they like best to give a home. Each lives in
/// one town, which the client says when they first meet, and remembers the player.
/// </summary>
public sealed class Collectors(WorldStore store, WorldGame game, Market market, CardPool pool) : IWorldModule
{
    /// <summary>The fewest and the most cards in a swap; how many of theirs they hold out; and how many copies one keeps before the next is one too many.</summary>
    public const int Least = 2, Most = 4, Shown = 3, Set = 3;
    /// <summary>What a card one has too many of counts for, and what must be reached of the worth of theirs, in hundredths.</summary>
    public const int Spare = 115, Enough = 95;
    /// <summary>After how many swaps one is an acquaintance, and a friend, who makes one a present.</summary>
    public const int Met = 2, Friend = 5;

    static bool Type(PoolCard x, string type) => x.TypeLine.Contains(type);

    static readonly string[] Dead = ["Zombie", "Skeleton", "Vampire", "Spirit", "Specter", "Wraith", "Shade", "Demon", "Imp", "Horror"];

    /// <summary>All of them. There are at least a dozen different cards of each one's kind in Alpha.</summary>
    public static readonly IReadOnlyList<Collector> All =
    [
        new("ottoline", "Ottoline Pike", (x, _, _) => Type(x, "Aura")),
        new("barnaby", "Barnaby Crumb", (x, _, _) => x.ManaValue == 1),
        new("ignatz", "Ignatz Volt", (x, _, _) => Type(x, "Artifact")),
        new("wilhelmina", "Mrs. Wilhelmina Stopes", (x, _, _) => x.Name.StartsWith('S')),
        new("dunk", "Dunk", (x, _, _) => Type(x, "Creature") && x.Colors.Contains("R")),
        new("perpetua", "Sister Perpetua", (x, _, _) => Dead.Any(t => Type(x, t))),
        new("hob", "Old Hob Marrow", (x, _, _) => Type(x, "Creature") && x.ManaValue >= 5),
        new("finch", "Finch", (x, _, _) => x.Colors.Contains("U")),
        new("quill", "Professor Quill", (x, _, _) => x.Name.Contains(" of ")),
        new("tam", "Tam and Tom", (x, _, rarity) => rarity == 0 && Type(x, "Creature")),
        new("lacrima", "Madame Lacrima", (_, c, _) => c.Wear >= 30),
        new("sprig", "Granny Sprig", (x, _, _) => x.Colors.Contains("G")),
    ];

    public string Key => "collectors";

    public string Tables => """
        if object_id('WorldCollector') is null create table WorldCollector (
            PlayerId int not null constraint FK_WorldCollector_Player references WorldPlayer on delete cascade, Who varchar(16) not null, Town int not null,
            Swaps int not null, Day int not null, Done bit not null, Offers nvarchar(max) not null, constraint PK_WorldCollector primary key (PlayerId, Who));
        """;

    sealed record Row(int Town, int Swaps, int Day, bool Done, string Offers)
    {
        public IReadOnlyList<SwapOffer> Held => JsonSerializer.Deserialize<IReadOnlyList<SwapOffer>>(Offers, WorldStore.Json);
    }

    public void Map(RouteGroupBuilder world)
    {
        var one = world.MapGroup("/players/{id:int}/collectors/{who}");
        one.MapGet("", (int id, string who, int town, int day) => View(id, who, town, day));
        one.MapPost("", (int id, string who, SwapDeal body) => Swap(id, who, body));
    }

    /// <summary>With the calendar put at another set they have other cards with them, unless they have swapped already that day.</summary>
    public void With(Work w, Deed deed)
    {
        if (deed.Kind == "turned")
            w.Execute("update WorldCollector set Day = -1 where PlayerId = @Player and Done = 0", new { deed.Player });
    }

    /// <summary>How often the player has swapped with each they know, for the page to greet them by.</summary>
    public object View(int player) => store.Together(w => w.Query<(string Who, int Swaps)>("select Who, Swaps from WorldCollector where PlayerId = @player", new { player })) is { Count: > 0 } known ? known.ToDictionary(x => x.Who, x => x.Swaps) : null;

    static Collector Need(string who) => All.FirstOrDefault(x => x.Key == who) ?? throw new RefusedException("There is nobody of that name here.");
    static Row Find(Work w, int player, string who) => w.Single<Row>("select Town, Swaps, Day, Done, Offers from WorldCollector with (updlock, holdlock) where PlayerId = @player and Who = @who", new { player, who });

    /// <summary>Goes up to one of them. On a new day they hold out other cards.</summary>
    public CollectorView View(int player, string who, int town, int day)
    {
        var one = Need(who);
        _ = store.Player(player) ?? throw new RefusedException("There is no such game.");
        return store.Together(w =>
        {
            var row = Find(w, player, who);
            if (row is null || row.Day < day)
            {
                var offers = JsonSerializer.Serialize(Draw(Random.Shared, one, row?.Swaps ?? 0, w.Released(player)), WorldStore.Json);
                if (row is null)
                    w.Execute("insert WorldCollector (PlayerId, Who, Town, Swaps, Day, Done, Offers) values (@player, @who, @town, 0, @day, 0, @offers)", new { player, who, town, day, offers });
                else
                    w.Execute("update WorldCollector set Day = @day, Done = 0, Offers = @offers where PlayerId = @player and Who = @who", new { player, who, day, offers });
                row = Find(w, player, who);
            }
            return Show(w, player, one, row);
        });
    }

    CollectorView Show(Work w, int player, Collector one, Row row, SwapOffer gift = null) => new(one.Key, row.Town, row.Swaps, row.Done, row.Held, Counts(one, w.Copies(player, hold: false)), gift);

    /// <summary>What they hold out: none of what they collect themselves, and dearer things for those they know.</summary>
    public IReadOnlyList<SwapOffer> Draw(Random chance, Collector one, int swaps, int released)
    {
        var (least, most) = swaps < Met ? (10, 45) : swaps < Friend ? (15, 110) : (25, 260);
        var shown = new List<SwapOffer>();
        for (var n = 0; n < Shown; n++)
            if (market.Draw(chance, n == 0 ? 1 : 2 - chance.Next(2), released, x => x.Price >= least && x.Price <= most && shown.All(s => s.Name != x.Name) && !Likes(one, x.Name, 0)) is { } card)
                shown.Add(new(n, card.Name, store.Printings.Any(chance, card.Name, released), false, card.Price));
        return shown;
    }

    bool Likes(Collector one, string name, int wear) => pool.Card(name) is { } x && market.Of(name) is { Price: > 0 } value && one.Likes(x, new Copy(0, name, null, false, false, wear, false, 0, 0, default, null, null, 0, 0), value.Rarity);

    /// <summary>What each copy they would take counts for. Of every card the best three are the player's to be fond of, and the rest are spare.</summary>
    public IReadOnlyDictionary<int, int> Counts(Collector one, IReadOnlyList<Copy> copies) =>
        copies.Where(x => !x.Stored).GroupBy(x => x.Name).SelectMany(pile => pile.OrderByDescending(market.Worth).ThenBy(x => x.Id).Select((x, i) => (Copy: x, Spare: i >= Set)))
            .Where(x => market.Seems(x.Copy) > 0 && Likes(one, x.Copy.Name, x.Copy.Wear)).ToDictionary(x => x.Copy.Id, x => market.Seems(x.Copy) * (x.Spare ? Spare : 100) / 100);

    /// <summary>Whether so much is enough for a card of theirs.</summary>
    public static bool Fair(int counts, SwapOffer offer) => counts * 100 >= offer.Worth * Enough;

    public Swapped Swap(int player, string who, SwapDeal deal)
    {
        var one = Need(who);
        var view = store.Together(w =>
        {
            var row = Find(w, player, who) ?? throw new RefusedException("You haven\u2019t met this collector yet.");
            if (row.Done)
                throw new RefusedException("You have swapped once today. Come back tomorrow.");
            var offer = row.Held.FirstOrDefault(x => x.Id == deal.Offer) ?? throw new RefusedException("That one isn\u2019t in the folder anymore.");
            var counts = Counts(one, w.Copies(player));
            var given = Receipts.Offered(w, player, deal.Copies, "One of those cards is a fake. I can\u2019t swap for it, sorry.");
            if (given.Count is < Least or > Most)
                throw new RefusedException(given.Count < Least ? "Two at the least. One would be lonely." : "Four at the most. There is only so much room in the folder.");
            if (given.Any(x => !counts.ContainsKey(x.Id)))
                throw new RefusedException("That isn\u2019t the sort they collect.");
            if (!Fair(given.Sum(x => counts[x.Id]), offer))
                throw new RefusedException("Your cards aren\u2019t worth enough for that one. Add another.");
            foreach (var x in given)
                w.Take(player, x.Id, "swapped");
            var copy = w.Gain(player, new NewCopy(offer.Name, "swapped", one.Name, offer.Set, offer.Foil));
            Receipts.Pass(w, player, given, copy, market.Worth);
            w.Deed(player, "swapped", offer.Name, 1, new { who, town = row.Town, gave = given.Select(x => x.Name) });
            // To those who are friends by now they give something, once, that has been put by for a while.
            SwapOffer gift = null;
            if (row.Swaps + 1 == Friend && market.Draw(Random.Shared, 1, w.Released(player), x => x.Price is >= 15 and <= 60) is { } card)
            {
                gift = new(0, card.Name, store.Printings.Any(Random.Shared, card.Name, w.Released(player)), true, card.Price);
                w.Gain(player, new NewCopy(gift.Name, "gift", one.Name, gift.Set, true));
                w.Deed(player, "gift", gift.Name, 1, new { who, town = row.Town });
            }
            w.Execute("update WorldCollector set Swaps += 1, Done = 1, Offers = @offers where PlayerId = @player and Who = @who", new { player, who, offers = JsonSerializer.Serialize(row.Held.Where(x => x.Id != offer.Id), WorldStore.Json) });
            return Show(w, player, one, Find(w, player, who), gift);
        });
        return new Swapped(game.Now(player), view);
    }
}
