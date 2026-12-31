using MTGDuel.Server.Cards;
using MTGDuel.Server.Play;

namespace MTGWorld.Server;

/// <summary>
/// A dungeon as the page names it when the player stands at its door: dungeon/12, or castle/12/3 for a castle and whose it is, or hold/3 for the keep of a land. Which kind it is,
/// how deep (1 to 5) and in which land comes of the world, which is the page's.
/// </summary>
public sealed record DungeonDoor(string Key, string Kind, int Depth, int Land)
{
    public bool Castle => Key?.StartsWith("castle/") == true;
    public bool Keep => Key?.StartsWith(Keeps.Prefix) == true;
}

/// <summary>A keep: whose land it is in, which kind of dungeon the client makes of it (src/world/dungeons/keeps), its lord and who lodges there.</summary>
public sealed record Keep(int Land, string Kind, string Lord, string Lodger)
{
    public string Key => $"{Keeps.Prefix}{Land}";
}

public static class Keeps
{
    public const string Prefix = "hold/";
    public static readonly IReadOnlyList<Keep> All =
    [
        new(0, "citadel", "reveille", "vesper"), new(1, "spire", "quorum", "ninth"), new(2, "bones", "ossric", "lint"),
        new(3, "cinders", "simmer", "temper"), new(4, "rootwood", "quercus", "gnaw"), new(8, "engine", "rexTacet", "cuckoo"),
    ];
    public static Keep Of(string key) => All.FirstOrDefault(x => x.Key == key);
    /// <summary>The keep somebody is in, its lord or its lodger, or null for a guardian of a pass.</summary>
    public static Keep With(string guardian) => All.FirstOrDefault(x => x.Lord == guardian || x.Lodger == guardian);
}

/// <summary>What there is for whoever gets to the end: a card, or so many packs of a set, or coins.</summary>
public sealed record DungeonPrize(string Card = null, string Pack = null, int Packs = 0, int Coins = 0);

/// <summary>What is known at the door: how the boss begins, the prize, what life one goes in with, and whether it has all been done.</summary>
/// <param name="PackName">The name of the set the packs are of.</param>
public sealed record DungeonView(string Key, string Boss, string DeckName, SideView Them, int Life, DungeonPrize Prize, string PackName, bool Done);

/// <summary>The dungeon the player is in the middle of: the life they have left, of how much, whether they have drunk from the fountain, whether a duel is on there that hasn't been played out, and how often they can still drink of what they carry themselves.</summary>
public sealed record DungeonRunView(string Key, int Life, int Most, bool Drunk, bool Dueling = false, int Flasks = 0);

/// <param name="Lodgers">Those who were beaten, by key: they are gone for good.</param>
public sealed record DungeonPart(DungeonRunView Run, IReadOnlyList<string> Lodgers = null);

/// <summary>What was in a chest, and what the player has now. Nothing at all where it had been emptied before.</summary>
/// <param name="More">The other cards that were in it, by name.</param>
public sealed record DungeonBox(string Card, string Pack, int Packs, int Coins, PlayerView Player, string PackName = null, IReadOnlyList<string> More = null);

public sealed record DungeonBoxed(string Key, int Box);

/// <summary>The numbers of the dungeons, and what chance puts in them.</summary>
public static class Dungeons
{
    /// <summary>
    /// The life one goes down with, which has to do for everyone there: the deeper, the more of them there are. Those in the way have the
    /// short life of the road, where the player would have eight.
    /// </summary>
    public static int Life(DungeonDoor at) => at.Keep ? KeepLife : at.Castle ? 24 : 20 + 2 * at.Depth;
    public const int KeepLife = 30;

    /// <summary>How much of it the fountain gives back, and how much beating a turnkey does. The one in a keep is right before its lord, and gives more.</summary>
    public const int Draught = 10, KeepDraught = 12, Relief = 8;
    public static int Drink(string key) => key.StartsWith(Keeps.Prefix) ? KeepDraught : Draught;

    /// <summary>How many there can be who have a key, each with a chest: those are the ones from <see cref="FirstKeyed"/> on.</summary>
    public const int Turnkeys = 3, FirstKeyed = 4;

    /// <summary>In a keep these are the lodger's trove, and those from <see cref="FirstMore"/> on lie about.</summary>
    public const int FirstTrove = 7, FirstMore = 10, MostBoxes = 16;

    /// <summary>What a turnkey is known by, of that number in that place.</summary>
    public static string Turnkey(string key, int n) => $"{key}/turnkey{n}";
    public static bool IsTurnkey(string key, string place) => Enumerable.Range(0, Turnkeys).Any(n => place == Turnkey(key, n));

    /// <summary>One who has a key: more life than others there, and from the third depth on a card more.</summary>
    public static Challenge Keyed(DungeonDoor at, Challenge with) =>
        with with { Kind = Balance.Road, More = 3 + at.Depth, Ahead = at.Depth < 3 ? null : new SeatAhead(0, 1), House = null };

    /// <summary>Whether a place is in a dungeon, a castle or a keep.</summary>
    public static bool Inside(string place) => place is not null && (place.StartsWith("dungeon/") || place.StartsWith("castle/") || place.StartsWith(Keeps.Prefix));

    public static readonly string[] Kinds = ["crypt", "library", "catacomb", "foundry", "cellar", "archive", "hive"];

    /// <summary>The one hive there is, as the page names it (src/world/dungeons).</summary>
    public const string Hive = "dungeon/hive";

    public static DungeonDoor Checked(DungeonDoor x) => x is { Keep: true }
        ? Keeps.Of(x.Key) is { } keep && keep.Kind == x.Kind && keep.Land == x.Land ? x with { Depth = Math.Clamp(x.Depth, 1, 5) } : throw new RefusedException("There is no such place.") :
        x is { Key: { Length: > 0 and <= 40 } key } && Kinds.Contains(x.Kind) && (key.StartsWith("dungeon/") || key.StartsWith("castle/")) && key == Hive == (x.Kind == "hive") && Bosses.Of(x.Kind, x.Castle, x.Land) is not null
            ? x with { Depth = Math.Clamp(x.Depth, 1, 5) }
            : throw new RefusedException("There is no such place.");

    /// <summary>The hive's lid stays on until the set is out that has its queen in it.</summary>
    public static void Open(DungeonDoor at, int released)
    {
        if (at.Kind == "hive" && released < Bosses.Stronghold)
            throw new RefusedException("This place is still shut. It opens when a later set comes out.");
    }

    /// <summary>Whom one plays at the end, and what they openly begin with: the deeper, the more.</summary>
    public static Challenge Boss(DungeonDoor at, int released)
    {
        var boss = Bosses.Of(at.Kind, at.Castle, at.Land);
        return new Challenge(boss.Name, boss.Name, at.Castle ? 3 : Math.Min(5, 3 + at.Depth / 2), boss.Body, More: at.Castle ? 2 : 2 + at.Depth,
            Ahead: at.Castle || at.Depth < 3 ? null : new SeatAhead(at.Depth > 4 ? 1 : 0, 1), Place: $"{at.Key}/boss") { Own = boss.At(released) };
    }

    /// <summary>The prize for getting to the end of it, which is told at the door and stays what it was said to be. From the hive one brings its queen home.</summary>
    public static DungeonPrize Prize(Random chance, DungeonDoor at, int released, Market market, Calendar calendar) => at.Keep
        // The best rare of so many, and packs with it.
        ? new(Card: Best(chance, 6, released, market), Pack: calendar.Sets[Math.Min(released, calendar.Sets.Count - 1)].Code, Packs: 3, Coins: 150 + 25 * at.Depth)
        : at.Kind == "hive" ? new(Card: "Sliver Queen") : chance.Next(10) switch
    {
        // The best of a few, the more of them the deeper it lies.
        < 5 => new(Card: Enumerable.Range(0, at.Castle ? 1 : 1 + at.Depth / 2).Select(_ => market.Draw(chance, 2, released)).MaxBy(x => x.Price).Name),
        < 8 => new(Pack: calendar.Sets[chance.Next(Math.Max(0, released - 2), Math.Min(released, calendar.Sets.Count - 1) + 1)].Code, Packs: at.Castle ? 1 : 1 + at.Depth / 2),
        _ => new(Coins: 60 + 40 * at.Depth + 5 * chance.Next(9)),
    };

    static string Best(Random chance, int of, int released, Market market, Func<CardValue, bool> may = null) => Enumerable.Range(0, of).Select(_ => market.Draw(chance, 2, released, may)).Where(x => x is not null).MaxBy(x => x.Price)?.Name;

    /// <summary>What a lodger has put by: one of the dearest cards there are by then, two good rares, of which one suits the keep, and packs of the oldest set there is.</summary>
    public static (IReadOnlyList<(string Card, bool Foil)> Cards, string Pack, int Packs, int Coins) Trove(Random chance, int box, Keep keep, int released, Market market, CardPool pool, Calendar calendar)
    {
        bool Suits(CardValue x) => pool.Card(x.Name) is { } card && (keep.Land > 4 ? card.Colors.Count == 0 : card.Colors.Contains($"{"WUBRG"[keep.Land]}"));
        switch (box - FirstTrove)
        {
            // The strongbox: beyond price, of the land's own if there is one to be had.
            case 0:
                var dear = market.Values.Where(x => x.Price >= Market.Precious && !x.Joke && calendar.IsOut(x.Name, released)).ToList();
                var own = dear.Where(Suits).ToList();
                var from = own.Count > 0 && chance.Next(3) > 0 ? own : dear;
                return ([(from.Count > 0 ? from[chance.Next(from.Count)].Name : Best(chance, 12, released, market), false)], null, 0, 0);
            // The glass case: foils, if there are any.
            case 1:
                var first = Best(chance, 5, released, market, Suits) ?? Best(chance, 5, released, market);
                return ([(first, true), (Best(chance, 5, released, market, x => x.Name != first), true)], null, 0, 0);
            // The velvet chest.
            default:
                return ([], calendar.Sets[0].Code, 3, 400);
        }
    }

    /// <summary>How rare the card is in a chest: 0 and 1 lie about, 2 is hidden, and from 4 on they are the turnkeys'.</summary>
    public static int Rarity(int box, int depth) => box >= FirstMore ? depth > 3 ? 2 : 1 : box >= FirstKeyed ? depth > 3 ? 2 : 1 : box == 2 ? 2 : Math.Min(2, (box + depth) / 2);
}
