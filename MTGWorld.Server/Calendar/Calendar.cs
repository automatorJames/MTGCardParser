using System.Text.Json;
using MTGDuel.Server.Cards;

namespace MTGWorld.Server;

/// <summary>A card on a print sheet: how often it stood there, how rare we call it, and its colors.</summary>
public sealed record SheetCard(string Name, int Copies, int Rarity, IReadOnlyList<string> Colors);

/// <summary>
/// A set as it came out: <see cref="Cards"/> are its cards by the rarity they had in it, common, uncommon,
/// rare, each once and basic lands not at all. <see cref="Sheets"/> are what its packs were cut from, the sheet of commons, that of uncommons
/// and that of rares, with every card as often as it stood there, basic lands too; <see cref="Booster"/> is how many cards of a pack came from
/// each, and <see cref="Balanced"/> whether there was a common of every color in it.
/// </summary>
public sealed record CardSet(int Index, string Key, string Name, string Code, IReadOnlyList<string> Also, DateOnly Released, IReadOnlyList<IReadOnlyList<string>> Cards) : WorldSet(Index, Key, Name, Code)
{
    public IReadOnlyList<IReadOnlyList<SheetCard>> Sheets { get; init; }
    public Recipe Booster { get; init; }
    public bool Balanced { get; init; }
    public int Count => Cards.Sum(x => x.Count);
}

/// <summary>
/// The sets of the real world in the order they come out in this one (tools/world/sets.py). How far a player has come is a
/// number, <c>released</c>: the index of the latest set that is out, 0 at the start. A card is out once any of its sets is.
/// Only cards that are traded are in it, which are those the engine can run. Alpha stands for Beta and Unlimited too.
/// </summary>
public sealed class Calendar : ICalendar
{
    sealed record Row(string Key, string Name, string Code, string[] Also, DateOnly Released, string[] Common, string[] Uncommon, string[] Rare);
    /// <summary>A set's packs (tools/world/sheets.py): for each sheet its cards by how often they stand on it. Without sheets every card stands once on that of its rarity.</summary>
    sealed record Made(string Code, int[] Pack, bool Balanced, Dictionary<string, Dictionary<int, string[]>> Sheets);

    /// <summary>The sets, the place of each by its codes, and for each card its sets and how rare it was in them. Read when first asked for.</summary>
    sealed record Pages(IReadOnlyList<CardSet> Sets, Dictionary<string, int> Codes, Dictionary<string, List<(int Set, int Rarity)>> Cards);

    readonly Lazy<Pages> _pages;
    Dictionary<string, int> Codes => _pages.Value.Codes;
    Dictionary<string, List<(int Set, int Rarity)>> Cards => _pages.Value.Cards;
    public IReadOnlyList<CardSet> Sets => _pages.Value.Sets;

    public Calendar(CardPool pool) => _pages = new(() => Read(pool.Card));

    static T[] File<T>(string name) => JsonSerializer.Deserialize<T[]>(System.IO.File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Calendar", name)), JsonSerializerOptions.Web);

    static Pages Read(Func<string, PoolCard> card)
    {
        var rows = File<Row>("sets.json");
        var made = File<Made>("sheets.json").ToDictionary(x => x.Code);
        var all = new Pages([.. rows.Select((x, i) => new CardSet(i, x.Key, x.Name, x.Code, x.Also, x.Released, [.. new[] { x.Common, x.Uncommon, x.Rare }.Select(c => c.Where(n => card(n) is not null).ToList())])).Select(x => Boosters(x, made[x.Code], card))], new(StringComparer.OrdinalIgnoreCase), []);
        foreach (var set in all.Sets)
        {
            foreach (var code in set.Also.Append(set.Code).Append(set.Key))
                all.Codes.TryAdd(code, set.Index);
            for (var rarity = 0; rarity < set.Cards.Count; rarity++)
                foreach (var name in set.Cards[rarity])
                {
                    if (!all.Cards.TryGetValue(name, out var sets))
                        all.Cards[name] = sets = [];
                    sets.Add((set.Index, rarity));
                }
        }
        return all;
    }

    static readonly string[] SheetNames = ["common", "uncommon", "rare"];

    /// <summary>The set with what its packs are made of. One without a sheet of rares, as the packs of eight have none, has its rares each once for whoever wants one of them.</summary>
    static CardSet Boosters(CardSet set, Made made, Func<string, PoolCard> card)
    {
        var rarity = set.Cards.SelectMany((x, r) => x.Select(n => (n, r))).ToDictionary(x => x.n, x => x.r);
        IReadOnlyList<SheetCard> Sheet(string name, int r) => made.Sheets?.GetValueOrDefault(name) is { } sheet
            ? [.. sheet.SelectMany(x => x.Value.Where(n => rarity.ContainsKey(n) || Starters.IsFree(n)).Select(n => new SheetCard(n, x.Key, rarity.GetValueOrDefault(n), card(n)?.Colors ?? [])))]
            : [.. set.Cards[r].Select(n => new SheetCard(n, 1, r, card(n).Colors))];
        return set with { Sheets = [.. SheetNames.Select(Sheet)], Booster = new Recipe(made.Pack[0], made.Pack[1], made.Pack[2], Lands: true), Balanced = made.Balanced };
    }

    /// <summary>A set's place in the calendar by its code ("leb" is Alpha's too) or key; -1 for one that isn't in it.</summary>
    public int IndexOf(string code) => code is not null && Codes.TryGetValue(code, out var index) ? index : -1;

    public CardSet Set(string code) => IndexOf(code) is >= 0 and var index ? Sets[index] : null;

    /// <summary>The set a card first came out in, or null for one of none of these.</summary>
    public CardSet FirstSet(string card) => Cards.TryGetValue(card, out var sets) ? Sets[sets[0].Set] : null;

    /// <summary>Every set of the calendar with the card in it, the oldest first.</summary>
    public IReadOnlyList<CardSet> SetsOf(string card) => Cards.TryGetValue(card, out var sets) ? [.. sets.Select(x => Sets[x.Set])] : [];

    /// <summary>How rare a card was in a set: 0 common, 1 uncommon, 2 rare; null if it wasn't in it.</summary>
    public int? RarityIn(string card, string set) => Cards.TryGetValue(card, out var sets) && IndexOf(set) is var index && sets.Any(x => x.Set == index) ? sets.First(x => x.Set == index).Rarity : null;

    /// <summary>Basic lands always are.</summary>
    public bool IsOut(string card, int released) => Starters.IsFree(card) || Cards.TryGetValue(card, out var sets) && sets[0].Set <= released;

    IReadOnlyList<WorldSet> ICalendar.Sets => Sets;
    WorldSet ICalendar.FirstSet(string card) => FirstSet(card);
    IReadOnlyList<WorldSet> ICalendar.SetsOf(string card) => SetsOf(card);

    /// <summary>The sets that are out, the oldest first.</summary>
    public IReadOnlyList<CardSet> Out(int released) => [.. Sets.Take(released + 1)];

    /// <summary>The cards that are out, each once.</summary>
    public IEnumerable<string> CardsOut(int released) => Cards.Where(x => x.Value[0].Set <= released).Select(x => x.Key);
}
