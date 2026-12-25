using MTGDuel.Server.Cards;

namespace MTGWorld.Server;

/// <summary>Where and when a price is asked for: in which player's world, which town by its number on the map and in which land, on which of the game's days, and with which sets out.</summary>
public sealed record Place(int Seed, int Town, int Land, int Day, int Released)
{
    /// <summary>Four to a year, each of so many days. Every one has its fashion, the same in all the lands (<see cref="Market.Fashion"/>).</summary>
    public const int SeasonDays = 6;
    public int Season => Math.Max(0, Day) / SeasonDays % 4;

    /// <summary>In the lands of no store of their own (5 to 7), cards go by the book: they are worth there what they are worth.</summary>
    public bool ByTheBook => Land is >= 5 and <= 7;

    /// <summary>Luck that is the same each time it is asked for, for so many days on end, and doesn't turn in every town at once.</summary>
    internal Random Luck(int salt, int days) => new(unchecked((Seed * 7919 + Town * 104729 + (Math.Max(0, Day) + Town) / days * 1299709 + salt * 15485863) & int.MaxValue));
}

/// <summary>How a town leans on a card: what it is worth there, in hundredths of what it is worth, and what that is most of all for: plenty, scarce, sought, stale or season; null where it is for nothing.</summary>
public sealed record Leaning(int Percent, string Why)
{
    public static readonly Leaning None = new(100, null);
}

/// <summary>What cards are worth in one town and not in another, which is what there is to trade on.</summary>
public sealed partial class Market
{
    /// <summary>What a land has plenty of is worth less there, by so many hundredths, and what its enemies make more. A set the town is mad about or tired of, and the season's fashion, do the same.</summary>
    public const int Plenty = 10, Scarce = 10, Sought = 10, Stale = 8, Seasonal = 8;
    /// <summary>For how many days a town keeps to its set, and a keeper goes on missing a card.</summary>
    public const int SetDays = 8, MissingDays = 3;

    /// <summary>What each season asks for.</summary>
    public static readonly IReadOnlyList<Taste> Fashion =
    [
        new("creatures", x => x.TypeLine.Contains("Creature")), new("instants and sorceries", x => x.TypeLine.Contains("Instant") || x.TypeLine.Contains("Sorcery")),
        new("artifacts", x => x.TypeLine.Contains("Artifact")), new("enchantments", x => x.TypeLine.Contains("Enchantment")),
    ];

    /// <summary>
    /// What a copy of a card is worth here and now, in coins, by the town, the season, its set and its condition. Everybody who
    /// deals in cards goes by this and adds or takes off their own share. A fake is worth nothing.
    /// </summary>
    public int Here(Place at, string name, string set, int wear, bool foil, bool fake = false) =>
        Worth(name, wear, foil, fake) is > 0 and var worth ? Math.Max(2, (int)Math.Round(worth * Lean(at, name, set).Percent / 100m)) : 0;
    public int Here(Place at, Copy x) => Here(at, x.Name, x.Set, x.Wear, x.Foil, x.Fake);

    /// <summary>The sets a town is mad about and tired of just now, by their places in the calendar. There must be two for the one, and three for the other.</summary>
    public (int? Sought, int? Stale) Sets(Place at)
    {
        if (at.ByTheBook || at.Released < 1)
            return (null, null);
        var luck = at.Luck(3, SetDays);
        // What is new is what is talked about, as often as not.
        var sought = luck.Next(2) == 0 ? at.Released : luck.Next(at.Released + 1);
        return (sought, at.Released < 2 ? null : (sought + 1 + luck.Next(at.Released)) % (at.Released + 1));
    }

    public Leaning Lean(Place at, string name, string set)
    {
        if (at.ByTheBook || _card(name) is not { } card)
            return Leaning.None;
        var why = new List<(string Why, int By)>(4);
        if (at.Land < 5 && card.Colors.Count > 0)
        {
            string Color(int land) => "WUBRG"[land % 5].ToString();
            if (card.Colors.Contains(Color(at.Land)))
                why.Add(("plenty", -Plenty));
            else if (card.Colors.Contains(Color(at.Land + 2)) || card.Colors.Contains(Color(at.Land + 3)))
                why.Add(("scarce", Scarce));
        }
        else if (at.Land >= 5 && card.TypeLine.Contains("Artifact"))
            why.Add(("plenty", -Plenty));
        var (sought, stale) = Sets(at);
        if (sought is { } a && _calendar.Sets[a].Code == set)
            why.Add(("sought", Sought));
        if (stale is { } b && _calendar.Sets[b].Code == set)
            why.Add(("stale", -Stale));
        if (Fashion[at.Season].Likes(card))
            why.Add(("season", Seasonal));
        var all = why.Sum(x => x.By);
        return all == 0 ? Leaning.None : new(100 + all, why.Where(x => Math.Sign(x.By) == Math.Sign(all)).MaxBy(x => Math.Abs(x.By)).Why);
    }

    /// <summary>
    /// The one card the keeper of a town is missing these days, and pays well for: one that is out, neither trifling nor beyond
    /// anybody's means. It is known without having been there, so that it can be told of in the next town and turn up there.
    /// </summary>
    public string Missing(Place at)
    {
        if (at.ByTheBook)
            return null;
        var luck = at.Luck(5, MissingDays);
        return Draw(luck, luck.Next(10) switch { < 3 => 0, < 8 => 1, _ => 2 }, at.Released, x => x.Price is >= 12 and <= 250)?.Name;
    }

    /// <summary>Which spell of missing something it is, to tell one from the next once it has been brought.</summary>
    public static int Spell(Place at) => (Math.Max(0, at.Day) + at.Town) / MissingDays;

    /// <summary>What is given for that card: more than it is worth, and something for the trouble.</summary>
    public int Longs(Place at, Copy x) => Here(at, x) is > 0 and var worth ? worth * 140 / 100 + 8 : 0;
}
