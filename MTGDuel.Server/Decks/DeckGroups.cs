using System.Text;
using System.Text.Json;

namespace MTGDuel.Server.Decks;

/// <summary>A named group of saved decks, by their ids ("DSK Curated"): the setup screen lists, and draws random decks from, only those.</summary>
public sealed record DeckGroup(string Id, string Name, IReadOnlyList<string> DeckIds);

/// <summary>A group as the setup screen saves it.</summary>
public sealed record DeckGroupInput(string Name, IReadOnlyList<string> DeckIds);

/// <summary>
/// The player's deck groups, all in one JSON file beside the decks' folder (the decks themselves know nothing of them). A deck
/// may be in several; one that has been deleted stays named in its groups and is simply not found.
/// </summary>
public sealed class DeckGroups(string path)
{
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    readonly Lock _lock = new();

    /// <summary>The groups, by name.</summary>
    public IReadOnlyList<DeckGroup> All()
    {
        lock (_lock)
            return Read();
    }

    /// <summary>Saves a new group, or the one with <paramref name="id"/>; null when there's none by that id.</summary>
    public DeckGroup Save(string id, DeckGroupInput input)
    {
        var name = input.Name?.Trim() ?? "";
        if (name.Length == 0)
            throw new ArgumentException("A group needs a name.");
        lock (_lock)
        {
            var groups = Read();
            if (id is not null && groups.All(x => x.Id != id))
                return null;
            if (groups.FirstOrDefault(x => x.Id != id && string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)) is { } same)
                throw new ArgumentException($"There's already a group called {same.Name}.");
            var group = new DeckGroup(id ?? Guid.NewGuid().ToString("N")[..10], name, (input.DeckIds ?? []).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList());
            Write([.. groups.Where(x => x.Id != id), group]);
            return group;
        }
    }

    public bool Delete(string id)
    {
        lock (_lock)
        {
            var groups = Read();
            if (groups.All(x => x.Id != id))
                return false;
            Write(groups.Where(x => x.Id != id));
            return true;
        }
    }

    /// <summary>A deck was renamed, which changes its id: it stays in its groups.</summary>
    public void Renamed(string from, string to)
    {
        lock (_lock)
        {
            var groups = Read();
            if (from == to || !groups.Any(x => x.DeckIds.Contains(from, StringComparer.OrdinalIgnoreCase)))
                return;
            Write(groups.Select(x => x with { DeckIds = x.DeckIds.Select(d => string.Equals(d, from, StringComparison.OrdinalIgnoreCase) ? to : d).Distinct(StringComparer.OrdinalIgnoreCase).ToList() }));
        }
    }

    // (A file that can't be read isn't taken for an empty one, which the next save would then write over it.)
    List<DeckGroup> Read() =>
        File.Exists(path) ? JsonSerializer.Deserialize<List<DeckGroup>>(File.ReadAllText(path), Json).OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList() : [];

    void Write(IEnumerable<DeckGroup> groups)
    {
        if (Path.GetDirectoryName(path) is { Length: > 0 } folder)
            Directory.CreateDirectory(folder);
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(groups.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase), Json), new UTF8Encoding(false));
        File.Move(path + ".tmp", path, overwrite: true);
    }
}
