using MTGDuel.Server.Cards;

namespace MTGWorld.Server;

/// <summary>A card's pocket in the album, and how rare the card was in the set.</summary>
public sealed record Pocket(string Name, int Rarity);

/// <summary>
/// What there is for filling a part of a set: coins, packs of the set, and a card that shines: any of <see cref="Shines"/>, or
/// where there is but one, that. The key is what it is for: page/alpha/3, commons/alpha, uncommons/alpha, rares/alpha, set/alpha.
/// </summary>
public sealed record Reward(string Key, CardSet Set, IReadOnlyList<string> Needs, int Coins, int Packs = 0, IReadOnlyList<string> Shines = null);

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
        IReadOnlyList<string> Shining(int rarity) => [.. Those(rarity).Where(x => market.Of(x)?.Price < Market.Precious)];
        return
        [
            .. all.Chunk(Pockets).Select((page, i) => new Reward($"page/{set.Key}/{i + 1}", set, [.. page.Select(x => x.Name)], page.Sum(x => Coins[x.Rarity]))),
            new($"commons/{set.Key}", set, Those(0), 0, 2),
            new($"uncommons/{set.Key}", set, Those(1), 0, 3, Shining(1)),
            new($"rares/{set.Key}", set, Those(2), 0, 4, Shining(2)),
            new($"set/{set.Key}", set, [.. all.Select(x => x.Name)], all.Count * Grand, 0, [Finest(set)]),
        ];
    }

    /// <summary>What a key is for, or null if there is nothing of the kind yet.</summary>
    public Reward Find(string key, int released) =>
        key?.Split('/') is [_, var name, ..] && calendar.Out(released).FirstOrDefault(x => x.Key == name) is { } set ? Rewards(set).FirstOrDefault(x => x.Key == key) : null;

    /// <summary>Which cards of a set are in its pockets.</summary>
    public HashSet<string> Has(CardSet set, IEnumerable<Copy> copies) => [.. copies.Where(x => calendar.IndexOf(x.Set) == set.Index).Select(x => x.Name)];
}
