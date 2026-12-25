using MTGDuel.Server.Play;

namespace MTGWorld.Server;

/// <summary>
/// A dungeon as the page names it when the player stands at its door: dungeon/12, or castle/12/3 for a castle and whose it is. Which kind it is,
/// how deep (1 to 5) and in which land comes of the world, which is the page's.
/// </summary>
public sealed record DungeonDoor(string Key, string Kind, int Depth, int Land)
{
    public bool Castle => Key?.StartsWith("castle/") == true;
}

/// <summary>What there is for whoever gets to the end: a card, or so many packs of a set, or coins.</summary>
public sealed record DungeonPrize(string Card = null, string Pack = null, int Packs = 0, int Coins = 0);

/// <summary>What is known at the door: how the boss begins, the prize, what life one goes in with, and whether it has all been done.</summary>
/// <param name="PackName">The name of the set the packs are of.</param>
public sealed record DungeonView(string Key, string Boss, string DeckName, SideView Them, int Life, DungeonPrize Prize, string PackName, bool Done);

/// <summary>The dungeon the player is in the middle of: the life they have left, of how much, whether they have drunk from the fountain, and whether a duel is on there that hasn't been played out.</summary>
public sealed record DungeonRunView(string Key, int Life, int Most, bool Drunk, bool Dueling = false);

public sealed record DungeonPart(DungeonRunView Run);

/// <summary>What was in a chest, and what the player has now. Nothing at all where it had been emptied before.</summary>
public sealed record DungeonBox(string Card, string Pack, int Packs, int Coins, PlayerView Player, string PackName = null);

public sealed record DungeonBoxed(string Key, int Box);

/// <summary>The numbers of the dungeons, and what chance puts in them.</summary>
public static class Dungeons
{
    /// <summary>
    /// The life one goes down with, which has to do for everyone there, and how much of it the fountain gives back. Those in the way have the
    /// short life of the road, where the player would have eight.
    /// </summary>
    public const int Life = 20, Draught = 10;

    public static readonly string[] Kinds = ["crypt", "library", "catacomb", "foundry", "cellar", "archive", "hive"];

    /// <summary>The one hive there is, as the page names it (src/world/dungeons).</summary>
    public const string Hive = "dungeon/hive";

    public static DungeonDoor Checked(DungeonDoor x) =>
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
    public static DungeonPrize Prize(Random chance, DungeonDoor at, int released, Market market, Calendar calendar) => at.Kind == "hive" ? new(Card: "Sliver Queen") : chance.Next(10) switch
    {
        // The best of a few, the more of them the deeper it lies.
        < 5 => new(Card: Enumerable.Range(0, at.Castle ? 1 : 1 + at.Depth / 2).Select(_ => market.Draw(chance, 2, released)).MaxBy(x => x.Price).Name),
        < 8 => new(Pack: calendar.Sets[chance.Next(Math.Max(0, released - 2), Math.Min(released, calendar.Sets.Count - 1) + 1)].Code, Packs: at.Castle ? 1 : 1 + at.Depth / 2),
        _ => new(Coins: 60 + 40 * at.Depth + 5 * chance.Next(9)),
    };

    /// <summary>How rare the card is in a chest: 0 and 1 lie about, and 2 is hidden.</summary>
    public static int Rarity(int box, int depth) => box == 2 ? 2 : Math.Min(2, (box + depth) / 2);
}
