using System.Text.Json;
using System.Text.RegularExpressions;
using MTGDuel.Server.Decks;
using MTGEngine.Core;

namespace MTGDuel.Server.Cards;

/// <summary>
/// A card the deck builder offers: what it searches and filters on, the image it shows, and how many copies a deck may
/// hold (<see cref="Limit"/>; null for any number: basic lands, "a deck can have any number of cards named …").
/// Colors and types are the whole card's (both faces). <see cref="Sets"/> is every set it was printed in, oldest first.
/// </summary>
public sealed record PoolCard(string Name, IReadOnlyList<string> Faces, string ManaCost, double ManaValue, IReadOnlyList<string> Colors, IReadOnlyList<string> Identity,
    string TypeLine, IReadOnlyList<string> Types, string Rarity, string Set, IReadOnlyList<string> Sets, string Scan, string Art, int? Limit);

/// <summary>A set the pool's cards were printed in, with how many of them.</summary>
public sealed record PoolSet(string Code, string Name, string Released, string Type, int Cards);

/// <summary>Everything the deck builder needs, sent once and filtered in the browser (so the search keeps up with typing).</summary>
public sealed record PoolView(IReadOnlyList<PoolCard> Cards, IReadOnlyList<PoolSet> Sets);

/// <summary>
/// The cards a player may put in a deck: every card the engine can run (the corpus's few exceptions can't, so aren't
/// here), with the art catalog's printing, rarity, colors and images. Built on first use and again when the catalog
/// changes.
/// </summary>
public sealed partial class CardPool(DeckCatalog decks, CardCatalog cards)
{
    public const int DefaultLimit = 4;

    static readonly string[] TypeWords = ["Legendary", "Basic", "Snow", "World", "Creature", "Instant", "Sorcery", "Artifact", "Enchantment", "Planeswalker", "Land", "Battle", "Kindred", "Tribal"];
    static readonly Dictionary<string, int> Numbers = new(StringComparer.OrdinalIgnoreCase)
    {
        ["one"] = 1, ["two"] = 2, ["three"] = 3, ["four"] = 4, ["five"] = 5, ["six"] = 6, ["seven"] = 7, ["eight"] = 8, ["nine"] = 9, ["ten"] = 10,
    };

    [GeneratedRegex(@"A deck can have (any number of|up to (\w+)) cards named", RegexOptions.IgnoreCase)]
    private static partial Regex AnyNumber();

    readonly Lock _lock = new();
    PoolView _view;
    Dictionary<string, PoolCard> _byName;
    int _catalogCount = -1;

    public PoolView View()
    {
        lock (_lock)
        {
            if (_view is null || cards.Count != _catalogCount)
                Build();
            return _view;
        }
    }

    /// <summary>
    /// The one set every one of these cards was printed in (a reprint counts: a basic land is in nearly every set), or
    /// null when there's none, or a card isn't known. Where several are, the one most of <paramref name="chosen"/> (the
    /// sets of the printings a deck picked) come from, then a main set (an expansion or core set) before others, then the
    /// earliest.
    /// </summary>
    public PoolSet OneSet(IEnumerable<string> names, IEnumerable<string> chosen = null)
    {
        HashSet<string> common = null;
        foreach (var name in names.Distinct())
        {
            if (Card(name) is not { Sets.Count: > 0 } card)
                return null;
            if (common is null)
                common = [.. card.Sets];
            else
                common.IntersectWith(card.Sets);
            if (common.Count == 0)
                return null;
        }
        if (common is null)
            return null;
        var picked = (chosen ?? []).Where(x => x is not null).GroupBy(x => x).ToDictionary(x => x.Key, x => x.Count());
        var sets = View().Sets.ToDictionary(x => x.Code);
        return common.Select(code => sets.TryGetValue(code, out var set) ? set : new PoolSet(code, code.ToUpperInvariant(), "", "", 0))
            .OrderByDescending(x => picked.GetValueOrDefault(x.Code))
            .ThenBy(x => x.Type is "expansion" or "core" ? 0 : 1)
            .ThenBy(x => x.Released)
            .First();
    }

    /// <summary>The pool's card for a name as the corpus writes it, or null.</summary>
    public PoolCard Card(string name)
    {
        View();
        return name is not null && _byName.TryGetValue(name, out var card) ? card : null;
    }

    /// <summary>How many copies of a card a deck may hold: null for any number.</summary>
    public int? Limit(string name) => Card(name) is { } card ? card.Limit : DefaultLimit;

    /// <summary>
    /// What's wrong with a deck: cards the engine can't run (or doesn't know) and cards over their copy limit, main
    /// deck and sideboard together. Empty when it can be played.
    /// </summary>
    public IReadOnlyList<string> Problems(IReadOnlyList<DeckEntry> main, IReadOnlyList<DeckEntry> side)
    {
        var problems = new List<string>();
        foreach (var group in main.Concat(side).GroupBy(x => x.Name))
        {
            var count = group.Sum(x => x.Count);
            if (Card(group.Key) is not { } card)
                problems.Add($"{group.Key}: not a card the engine can run");
            else if (card.Limit is { } limit && count > limit)
                problems.Add($"{group.Key}: {count} copies (at most {limit})");
        }
        if (main.Sum(x => x.Count) == 0)
            problems.Add("The main deck is empty");
        return problems;
    }

    void Build()
    {
        _catalogCount = cards.Count;
        var names = decks.RunnableNames.Order(StringComparer.Ordinal).ToList();
        var entries = cards.Lookup(names);
        var sets = LoadSets();
        var list = new List<PoolCard>(names.Count);
        foreach (var name in names)
            list.Add(entries.TryGetValue(name, out var entry) ? FromCatalog(name, entry) : FromRules(name));
        _byName = list.ToDictionary(x => x.Name);
        var counts = list.SelectMany(x => x.Sets).GroupBy(x => x).ToDictionary(x => x.Key, x => x.Count());
        var poolSets = counts.Select(x => sets.TryGetValue(x.Key, out var s) ? s with { Cards = x.Value } : new PoolSet(x.Key, x.Key.ToUpperInvariant(), "", "", x.Value))
            .OrderByDescending(x => x.Released, StringComparer.Ordinal).ThenBy(x => x.Name, StringComparer.Ordinal).ToList();
        _view = new PoolView(list, poolSets);
    }

    PoolCard FromCatalog(string name, JsonElement entry)
    {
        var faces = entry.GetProperty("faces").EnumerateArray().ToList();
        var typeLine = String(entry, "typeLine") ?? "";
        var oracle = string.Join("\n", faces.Select(x => String(x, "oracleText") ?? ""));
        var definition = decks.Definition(name);
        return new PoolCard(
            name,
            faces.Select(x => String(x, "name")).Where(x => x is not null).ToList(),
            String(faces[0], "manaCost") ?? "",
            entry.TryGetProperty("manaValue", out var mv) && mv.ValueKind == JsonValueKind.Number ? mv.GetDouble() : definition?.ManaCost.ManaValue ?? 0,
            Strings(entry, "colors"),
            Strings(entry, "colorIdentity"),
            typeLine,
            TypesOf(typeLine),
            String(entry, "rarity") ?? "common",
            String(entry, "set") ?? "",
            entry.TryGetProperty("printings", out var printed) ? printed.EnumerateArray().Select(x => x.GetString()).ToList() : [String(entry, "set") ?? ""],
            String(faces[0], "scan"),
            String(faces[0], "art"),
            LimitOf(typeLine, oracle));
    }

    /// <summary>A card the art catalog lacks: what the engine's definition says.</summary>
    PoolCard FromRules(string name)
    {
        var definition = decks.Definition(name);
        var types = definition is null ? [] : definition.Supertypes.Concat(definition.Types).ToList();
        var typeLine = definition is null ? "" : string.Join(" ", types) + (definition.Subtypes.Count > 0 ? " — " + string.Join(" ", definition.Subtypes) : "");
        var colors = definition?.Colors.Select(c => c switch { Color.White => "W", Color.Blue => "U", Color.Black => "B", Color.Red => "R", _ => "G" }).Order().ToList() ?? [];
        return new PoolCard(name, [name], definition?.ManaCost.ToString() ?? "", definition?.ManaCost.ManaValue ?? 0, colors, colors, typeLine, TypesOf(typeLine),
            "common", "", [], null, null, LimitOf(typeLine, ""));
    }

    static int? LimitOf(string typeLine, string oracle)
    {
        if (typeLine.Contains("Basic") && typeLine.Contains("Land"))
            return null;
        if (AnyNumber().Match(oracle) is { Success: true } match)
            return match.Groups[2].Success ? Numbers.GetValueOrDefault(match.Groups[2].Value, DefaultLimit) : null;
        return DefaultLimit;
    }

    static IReadOnlyList<string> TypesOf(string typeLine)
    {
        var words = typeLine.Split("//").SelectMany(face => face.Split('—')[0].Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return TypeWords.Where(words.Contains).Select(x => x == "Tribal" ? "Kindred" : x).Distinct().ToList();
    }

    Dictionary<string, PoolSet> LoadSets()
    {
        var path = Path.Combine(Path.GetDirectoryName(cards.Path)!, "sets.json");
        var sets = new Dictionary<string, PoolSet>();
        if (!File.Exists(path))
            return sets;
        using var stream = File.OpenRead(path);
        using var document = JsonDocument.Parse(stream);
        foreach (var set in document.RootElement.EnumerateObject())
            sets[set.Name] = new PoolSet(set.Name, String(set.Value, "name") ?? set.Name, String(set.Value, "released") ?? "", String(set.Value, "type") ?? "", 0);
        return sets;
    }

    static string String(JsonElement e, string key) => e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    static IReadOnlyList<string> Strings(JsonElement e, string key) =>
        e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().Select(x => x.GetString()).ToList() : [];
}
