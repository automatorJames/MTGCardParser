using System.Text;
using System.Text.Json;
using MTGDuel.Server.Cards;

namespace MTGDuel.Server.Decks;

/// <summary>A deck a player built: its name, cards and notes, as saved.</summary>
public sealed record UserDeck(string Id, string Name, IReadOnlyList<DeckEntry> Main, IReadOnlyList<DeckEntry> Sideboard, string Notes, DateTime CreatedUtc, DateTime ModifiedUtc,
    // The format it was built for ("pauper", for one imported from the net decks): a searching bot guesses its
    // opponent's deck from that format's lists. Null: none.
    string Format = null,
    // What kind of deck it is (DeckTags): "custom" for one built here, "netdeck" and "format:pauper" for an imported
    // list, and so on. Null on a deck saved before decks had tags: inferred (DeckTags.Infer).
    IReadOnlyList<string> Tags = null);

/// <summary>A saved deck in the deck list: <see cref="Problems"/> says why it can't be played yet (none when it can).</summary>
public sealed record UserDeckSummary(string Id, string Name, int MainCount, int SideboardCount, IReadOnlyList<string> Colors, DateTime ModifiedUtc, IReadOnlyList<string> Problems,
    // The one set all its cards were printed in (CardPool.OneSet), if there is one.
    string Set = null, string SetName = null, string Format = null, IReadOnlyList<string> Tags = null);

/// <summary>A deck as the builder saves it.</summary>
public sealed record UserDeckInput(string Name, IReadOnlyList<DeckEntry> Main, IReadOnlyList<DeckEntry> Sideboard, string Notes, string Format = null, IReadOnlyList<string> Tags = null);

/// <summary>
/// The decks players build, one JSON file each in the user decks folder, named by the deck's name (made safe for a
/// file name). Any number of cards; at most four of each (basic lands and cards that say otherwise excepted); only
/// cards the engine can run. A deck that breaks those rules still saves (a deck in progress), with its problems listed,
/// but can't be played. Either seat of a match can play one, as "my/&lt;id&gt;".
/// </summary>
public sealed class UserDecks(string folder, CardPool pool, Printings printings = null)
{
    public const string Prefix = "my/";

    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    readonly Lock _lock = new();
    // Each deck file's summary (null until one is asked for) and whether it's a bot playtest deck, kept while the file and
    // the card pool are unchanged: checking every card of a few hundred decks against the pool took most of a second each
    // time the deck list was asked for.
    readonly Dictionary<string, (DateTime Written, long Length, bool Bot, PoolView Pool, UserDeckSummary Summary)> _summaries = new(StringComparer.OrdinalIgnoreCase);

    public string Folder => folder;

    /// <summary>The deck library, whose decks a match plays as "lib/&lt;source&gt;/&lt;id&gt;" (none: they can't be played).</summary>
    public DeckLibrary Library { get; init; }

    /// <summary>The saved decks, most recently changed first; without the bot playtests' (tagged <see cref="DeckTags.BotPlaytest"/>) unless <paramref name="bots"/>, and those aren't checked then.</summary>
    public IReadOnlyList<UserDeckSummary> All(bool bots = true)
    {
        if (!Directory.Exists(folder))
            return [];
        var view = pool.View();
        var summaries = new List<UserDeckSummary>();
        lock (_summaries)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var path in Directory.EnumerateFiles(folder, "*.json"))
            {
                seen.Add(path);
                var info = new FileInfo(path);
                var known = _summaries.TryGetValue(path, out var cached) && cached.Written == info.LastWriteTimeUtc && cached.Length == info.Length ? cached : default;
                if (known.Written == default)
                {
                    if (Load(path) is not { } loaded)
                        continue;
                    known = (info.LastWriteTimeUtc, info.Length, TagsOf(loaded).Contains(DeckTags.BotPlaytest), null, null);
                    if (bots || !known.Bot)
                        known = known with { Pool = view, Summary = Summary(loaded) };
                    _summaries[path] = known;
                }
                if (known.Bot && !bots)
                    continue;
                if (known.Summary is null || known.Pool != view)
                {
                    if (Load(path) is not { } deck)
                        continue;
                    _summaries[path] = known = known with { Pool = view, Summary = Summary(deck) };
                }
                summaries.Add(known.Summary);
            }
            foreach (var gone in _summaries.Keys.Where(x => !seen.Contains(x)).ToList())
                _summaries.Remove(gone);
        }
        return summaries.OrderByDescending(x => x.ModifiedUtc).ToList();
    }

    public UserDeck Get(string id) => IsSafeId(id) && File.Exists(PathOf(id)) ? Load(PathOf(id)) : null;

    /// <summary>Saves a deck under its name: a new one, or the one with <paramref name="id"/> (renamed when its name changed). Returns the saved deck.</summary>
    public UserDeck Save(string id, UserDeckInput input)
    {
        var name = string.IsNullOrWhiteSpace(input.Name) ? "Untitled deck" : input.Name.Trim();
        var newId = IdFor(name);
        if (newId.Length == 0)
            throw new ArgumentException("A deck needs a name with a letter or digit in it.");
        lock (_lock)
        {
            Directory.CreateDirectory(folder);
            var previous = id is not null ? Get(id) : null;
            if (newId != id && File.Exists(PathOf(newId)))
                throw new ArgumentException($"There's already a deck called {Get(newId)?.Name ?? name}.");
            var now = DateTime.UtcNow;
            var format = input.Format ?? previous?.Format;
            var tags = DeckTags.Clean(input.Tags) ?? previous?.Tags ?? DeckTags.Infer(format);
            var deck = new UserDeck(newId, name, Merge(input.Main), Merge(input.Sideboard), input.Notes ?? "", previous?.CreatedUtc ?? now, now, format, tags);
            var temp = PathOf(newId) + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(deck, Json), new UTF8Encoding(false));
            File.Move(temp, PathOf(newId), overwrite: true);
            if (previous is not null && newId != id)
                File.Delete(PathOf(id));
            return deck;
        }
    }

    public bool Delete(string id)
    {
        lock (_lock)
        {
            if (!IsSafeId(id) || !File.Exists(PathOf(id)))
                return false;
            File.Delete(PathOf(id));
            return true;
        }
    }

    /// <summary>A saved deck as a match plays it, or null when there's none by that id.</summary>
    public DeckList AsDeckList(string id, DeckCatalog catalog)
    {
        if (Get(id) is not { } deck)
            return null;
        var problems = pool.Problems(deck.Main, deck.Sideboard);
        var missing = deck.Main.Where(x => catalog.Definition(x.Name) is null).Select(x => x.Name).ToList();
        // Copy-limit problems block play as unrunnable cards do; listed with them so the setup screen says why.
        missing.AddRange(problems.Where(x => x.Contains("copies")));
        return new DeckList(Prefix + deck.Id, deck.Format ?? "my", deck.Name, "your deck", deck.Main, deck.Sideboard, missing, MinimumCards: 1);
    }

    public IReadOnlyList<string> TagsOf(UserDeck deck) => deck.Tags ?? DeckTags.Infer(deck.Format);

    public UserDeckSummary Summary(UserDeck deck)
    {
        var entries = deck.Main.Concat(deck.Sideboard).ToList();
        var set = entries.Count == 0 ? null : pool.OneSet(entries.Select(x => x.Name), entries.Select(x => x.Printing?.Split(':')[0]));
        return new(deck.Id, deck.Name, deck.Main.Sum(x => x.Count), deck.Sideboard.Sum(x => x.Count),
            deck.Main.SelectMany(x => pool.Card(x.Name)?.Colors ?? []).Distinct().OrderBy(x => "WUBRG".IndexOf(x, StringComparison.Ordinal)).ToList(),
            deck.ModifiedUtc, pool.Problems(deck.Main, deck.Sideboard), set?.Code, set?.Name, deck.Format, deck.Tags ?? DeckTags.Infer(deck.Format));
    }

    /// <summary>
    /// The net decks (the repository's lists) saved as the player's own, each once: named by format, archetype and list
    /// number ("Pauper Affinity 919152"), with where it came from in its notes. A deck already saved under that name is
    /// left as it is. Returns how many were added.
    /// </summary>
    public int ImportNetDecks(DeckCatalog catalog)
    {
        var added = 0;
        foreach (var net in catalog.NetDecks)
        {
            var format = net.Format.Length > 0 ? char.ToUpperInvariant(net.Format[0]) + net.Format[1..] : net.Format;
            var name = $"{format} {net.Archetype} {net.Id.Split('/')[^1]}";
            if (Get(IdFor(name)) is not null)
                continue;
            Save(null, new UserDeckInput(name, net.Main, net.Sideboard, $"Imported from the net deck {net.Id}{(net.Source is { Length: > 0 } source ? $" ({source})" : "")}.", net.Format));
            added++;
        }
        return added;
    }

    public IReadOnlyList<string> Problems(UserDeck deck) => pool.Problems(deck.Main, deck.Sideboard);

    /// <summary>The same card listed twice counts once with both counts; nothing with a count below one.</summary>
    /// <summary>
    /// One entry a card, counts summed; the printing kept is the first one named that the card has (a reference to no
    /// printing of it is dropped, so the deck shows the default art).
    /// </summary>
    IReadOnlyList<DeckEntry> Merge(IReadOnlyList<DeckEntry> entries) =>
        (entries ?? []).Where(x => !string.IsNullOrWhiteSpace(x.Name) && x.Count > 0).GroupBy(x => x.Name.Trim())
            .Select(x => new DeckEntry(x.Key, x.Sum(e => e.Count), x.Select(e => printings?.Check(x.Key, e.Printing)).FirstOrDefault(p => p is not null))).ToList();

    UserDeck Load(string path)
    {
        try
        {
            return JsonSerializer.Deserialize<UserDeck>(File.ReadAllText(path), Json);
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            return null;
        }
    }

    string PathOf(string id) => Path.Combine(folder, id + ".json");

    /// <summary>A deck's id from its name: lower case letters, digits and dashes ("Mono-Red Burn!" is "mono-red-burn").</summary>
    public static string IdFor(string name)
    {
        var id = new StringBuilder();
        foreach (var c in name.Normalize(NormalizationForm.FormD).ToLowerInvariant())
            if (char.IsAsciiLetterOrDigit(c))
                id.Append(c);
            else if (char.IsWhiteSpace(c) || c is '-' or '_' or '.' or '/')
                if (id.Length > 0 && id[^1] != '-')
                    id.Append('-');
        return id.ToString().Trim('-');
    }

    static bool IsSafeId(string id) => !string.IsNullOrEmpty(id) && id.All(c => char.IsAsciiLetterOrDigit(c) || c == '-');
}
