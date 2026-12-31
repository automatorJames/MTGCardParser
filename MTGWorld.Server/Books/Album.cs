using MTGDuel.Server.Cards;

namespace MTGWorld.Server;

/// <summary>A card's pocket in the album, and how rare the card was in the set.</summary>
public sealed record Pocket(string Name, int Rarity);

/// <summary>
/// What there is for filling a part of a set: coins, packs of the set, and a card in mint condition (a foil, if there are any): one of <see cref="Gives"/>, or
/// where there is but one, that. The key is what it is for: page/alpha/3, commons/alpha, uncommons/alpha, rares/alpha, set/alpha.
/// </summary>
public sealed record Reward(string Key, CardSet Set, IReadOnlyList<string> Needs, int Coins, int Packs = 0, IReadOnlyList<string> Gives = null);

/// <summary>
/// The second time round: a page that has been full, and paid for, may be filled again with copies of a better sort: all of them clean, all
/// won, or all foils if there are any. What a page pays for it is a share of its first prize, in hundredths, and packs; and once the whole set is of the
/// sort there are packs, and a rare. The key is as a page's, with the round's for "page": won/alpha/3, won/alpha/all.
/// </summary>
public sealed record Round(string Key, int Percent, int Packs, int AllPacks);

/// <summary>
/// The album's pages: each set in the collector's order of its time, by color and then by name, nine pockets to a page; and
/// what is paid for filling them. What fills a pocket is a copy from that very set, and a real one.
/// </summary>
public sealed class Album(Calendar calendar, CardPool pool, Market market)
{
    public const int Pockets = 9;

    /// <summary>What a card adds to the prize of its page, by its rarity.</summary>
    public static readonly int[] Coins = [4, 10, 30];

    /// <summary>What there is for the whole of a set besides its finest card, for each card in it.</summary>
    public const int Grand = 5;

    readonly System.Collections.Concurrent.ConcurrentDictionary<int, IReadOnlyList<Pocket>> _sets = [];

    public IReadOnlyList<Pocket> Of(CardSet set) => _sets.GetOrAdd(set.Index, _ =>
        [.. set.Cards.SelectMany((names, rarity) => names.Select(x => new Pocket(x, rarity))).DistinctBy(x => x.Name).OrderBy(x => Section(pool.Card(x.Name))).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)]);

    /// <summary>White, blue, black, red, green, gold, artifacts, lands: as the client's binder.ts has it.</summary>
    static int Section(PoolCard x) => x.Types.Contains("Land") ? 7 : x.Colors.Count > 1 ? 5 : x.Colors.Count == 1 ? "WUBRG".IndexOf(x.Colors[0], StringComparison.Ordinal) : 6;

    /// <summary>The most a set has to give: its dearest card.</summary>
    string Finest(CardSet set) => Of(set).MaxBy(x => market.Of(x.Name)?.Price ?? 0).Name;

    /// <summary>What is to be had in a set: its pages in their order, its rarities, and all of it.</summary>
    public IReadOnlyList<Reward> Rewards(CardSet set)
    {
        var all = Of(set);
        IReadOnlyList<string> Those(int rarity) => [.. all.Where(x => x.Rarity == rarity).Select(x => x.Name)];
        // One precious card is enough, and that is the last prize of a set.
        IReadOnlyList<string> Lesser(int rarity) => [.. Those(rarity).Where(x => market.Of(x)?.Price < Market.Precious)];
        return
        [
            .. all.Chunk(Pockets).Select((page, i) => new Reward($"page/{set.Key}/{i + 1}", set, [.. page.Select(x => x.Name)], page.Sum(x => Coins[x.Rarity]))),
            new($"commons/{set.Key}", set, Those(0), 0, 2),
            new($"uncommons/{set.Key}", set, Those(1), 0, 3, Lesser(1)),
            new($"rares/{set.Key}", set, Those(2), 0, 4, Lesser(2)),
            new($"set/{set.Key}", set, [.. all.Select(x => x.Name)], all.Count * Grand, 0, [Finest(set)]),
        ];
    }

    /// <summary>What a key is for, or null if there is nothing of the kind yet.</summary>
    public Reward Find(string key, int released)
    {
        if (key?.Split('/') is not [var what, var name, ..] parts || calendar.Out(released).FirstOrDefault(x => x.Key == name) is not { } set)
            return null;
        var all = Rewards(set);
        if (RoundOf(key) is not { } round)
            return all.FirstOrDefault(x => x.Key == key);
        if (First(key) is not { } first || all.FirstOrDefault(x => x.Key == first) is not { } page)
            return null;
        return parts[2] == All ? new(key, set, page.Needs, 0, round.AllPacks, all.First(x => x.Key.StartsWith("rares/")).Gives) : new(key, set, page.Needs, page.Coins * round.Percent / 100, round.Packs);
    }

    /// <summary>What comes after a set's key where a round is for all of it.</summary>
    const string All = "all";

    /// <summary>
    /// The rounds. A page out of packs is clean already, so that this is next to nothing; what is won can't be bought, and pays as much
    /// again; and foils, where there are any (<see cref="Condition.Foils"/>), cost twice as much as others, and eight of a kind can be pressed into one (<see cref="Press"/>).
    /// </summary>
    public static readonly Round[] Rounds = [new("clean", 25, 0, 2), new("won", 100, 1, 4), .. Condition.Foils ? [new Round("foil", 150, 2, 10)] : Array.Empty<Round>()];
    public static Round RoundOf(string key) => Rounds.FirstOrDefault(x => key?.StartsWith(x.Key + "/") == true);

    /// <summary>The prize that has to be had before a round's: the page's own, or the whole set's.</summary>
    public static string First(string key) => key.Split('/') is [_, var set, var n] ? n == All ? $"set/{set}" : $"page/{set}/{n}" : null;

    /// <summary>Whether a copy counts in a round.</summary>
    public static bool Counts(Round round, Copy x) => round?.Key switch { null => true, "clean" => x.Wear < Condition.Grades[2].From, "won" => x.How == "won", _ => x.Foil };

    /// <summary>So many copies of one card out of one set, laid between two pages, come out as one foil.</summary>
    public const int Press = 8;

    /// <summary>Which cards of a set are in its pockets.</summary>
    public HashSet<string> Has(CardSet set, IEnumerable<Copy> copies, Round round = null) => [.. copies.Where(x => calendar.IndexOf(x.Set) == set.Index && Counts(round, x)).Select(x => x.Name)];
}
