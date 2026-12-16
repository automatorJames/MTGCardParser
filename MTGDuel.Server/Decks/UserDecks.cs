using System.Text;
using System.Text.Json;
using MTGDuel.Server.Cards;

namespace MTGDuel.Server.Decks;

/// <summary>A deck a player built: its name, cards and notes, as saved.</summary>
public sealed record UserDeck(string Id, string Name, IReadOnlyList<DeckEntry> Main, IReadOnlyList<DeckEntry> Sideboard, string Notes, DateTime CreatedUtc, DateTime ModifiedUtc);

/// <summary>A saved deck in the deck list: <see cref="Problems"/> says why it can't be played yet (none when it can).</summary>
public sealed record UserDeckSummary(string Id, string Name, int MainCount, int SideboardCount, IReadOnlyList<string> Colors, DateTime ModifiedUtc, IReadOnlyList<string> Problems);

/// <summary>A deck as the builder saves it.</summary>
public sealed record UserDeckInput(string Name, IReadOnlyList<DeckEntry> Main, IReadOnlyList<DeckEntry> Sideboard, string Notes);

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

    public string Folder => folder;

    public IReadOnlyList<UserDeckSummary> All()
    {
        if (!Directory.Exists(folder))
            return [];
        return Directory.EnumerateFiles(folder, "*.json").Select(Load).Where(x => x is not null)
            .OrderByDescending(x => x.ModifiedUtc).Select(Summary).ToList();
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
            var deck = new UserDeck(newId, name, Merge(input.Main), Merge(input.Sideboard), input.Notes ?? "", previous?.CreatedUtc ?? now, now);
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
        return new DeckList(Prefix + deck.Id, "my", deck.Name, "your deck", deck.Main, deck.Sideboard, missing, MinimumCards: 1);
    }

    public UserDeckSummary Summary(UserDeck deck) => new(deck.Id, deck.Name, deck.Main.Sum(x => x.Count), deck.Sideboard.Sum(x => x.Count),
        deck.Main.SelectMany(x => pool.Card(x.Name)?.Colors ?? []).Distinct().OrderBy(x => "WUBRG".IndexOf(x, StringComparison.Ordinal)).ToList(),
        deck.ModifiedUtc, pool.Problems(deck.Main, deck.Sideboard));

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
