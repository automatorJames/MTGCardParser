using System.Text.Json;
using MTGDuel.Server.Decks;

namespace MTGWorld.Server;

/// <summary>
/// A deck of Cup/decks.json (tools/world/cup_decks.py makes it): a "theme", sold ready made in every shop, or a "tuned" one, as good players bring it to a
/// tournament. It is legal from when the one set comes out until the set after the other does. <see cref="Word"/> says how it plays.
/// </summary>
public sealed record CupDeck(string Name, string Kind, string Word, string Colors, string First, string Last, IReadOnlyDictionary<string, int> Main, IReadOnlyDictionary<string, int> Side = null)
{
    public IReadOnlyList<DeckEntry> Cards { get; } = Entries(Main);
    public IReadOnlyList<DeckEntry> Beside { get; } = Entries(Side);
    static IReadOnlyList<DeckEntry> Entries(IReadOnlyDictionary<string, int> x) => x is null ? [] : [.. x.Select(c => new DeckEntry(c.Key, c.Value))];
}

/// <summary>The decks that are played in tournaments and sold ready made, and what lies where on which day.</summary>
public sealed class CupDecks(Calendar calendar, Market market)
{
    static readonly Lazy<IReadOnlyList<CupDeck>> _all = new(() =>
    {
        using var file = typeof(CupDecks).Assembly.GetManifestResourceStream("decks.json");
        return JsonSerializer.Deserialize<CupDeck[]>(file, JsonSerializerOptions.Web);
    });

    public static IReadOnlyList<CupDeck> All => _all.Value;
    public static CupDeck Of(string name) => All.FirstOrDefault(x => x.Name == name);

    public const string Theme = "theme", Tuned = "tuned";

    readonly Dictionary<string, int> _index = calendar.Sets.ToDictionary(x => x.Key, x => x.Index);
    public int First(CupDeck x) => _index[x.First];

    /// <summary>All that are legal while so many sets are out, the newest first.</summary>
    public IReadOnlyList<CupDeck> At(int released, string kind = null) =>
        [.. All.Where(x => (kind is null || x.Kind == kind) && _index[x.First] <= released && released <= _index[x.Last]).OrderByDescending(First).ThenBy(x => x.Name, StringComparer.Ordinal)];

    /// <summary>What its cards come to in the shops, the sideboard with them.</summary>
    public int Worth(CupDeck x) => x.Cards.Concat(x.Beside).Where(c => !Starters.IsFree(c.Name)).Sum(c => c.Count * market.Of(c.Name).Price);

    /// <summary>
    /// What is asked for it, everywhere the same: a tenth less than its cards one by one, as with packs. That is more than all of them together
    /// ever bring anywhere (<see cref="Terms.Best"/>, and what a town may lean on top), so that nobody buys one to take it apart.
    /// </summary>
    public int Price(CupDeck x) => (int)Math.Ceiling(Worth(x) * Pack.Share / 5) * 5;

    /// <summary>For how many days a shop has the same decks on its shelf.</summary>
    public const int ShelfDays = 4;

    /// <summary>
    /// What stands on a shop's shelf: three or four ready made ones, mostly of the latest sets and always one of the cheaper ones; and in the better shops
    /// one or two tuned ones, with no card dearer than such a shop has.
    /// </summary>
    public IReadOnlyList<CupDeck> Shelf(int seed, int town, int day, int grade, int released)
    {
        grade = Math.Clamp(grade, 0, Market.Grades.Length - 1);
        var chance = new Random(unchecked((seed * 7919 + town * 104729 + (Math.Max(0, day) + town) / ShelfDays * 1299709 + released * 15485863 + 71) & int.MaxValue));
        var themes = At(released, Theme);
        List<CupDeck> shelf = [];
        void Put(IEnumerable<CupDeck> of)
        {
            // Rather something in colors that aren't there yet.
            var those = of.Except(shelf).ToList();
            if (those.Where(x => shelf.All(s => s.Colors != x.Colors)).ToList() is { Count: > 0 } other)
                those = other;
            if (those.Count > 0)
                shelf.Add(those[chance.Next(those.Count)]);
        }
        Put(themes.OrderBy(Price).Take(Math.Max(3, themes.Count / 3)));
        Put(themes.Take(6));
        Put(themes.Take(8));
        if (grade > 0)
            Put(themes);
        for (var n = 0; n < grade; n++)
            Put(At(released, Tuned).Where(x => x.Cards.Concat(x.Beside).All(c => market.Of(c.Name) is not { } card || card.Price <= Market.Grades[grade].Dearest)));
        return [.. shelf.OrderBy(Price)];
    }
}
