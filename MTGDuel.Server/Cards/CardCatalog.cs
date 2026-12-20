using System.Text.Json;
using MTGDuel.Server.Decks;

namespace MTGDuel.Server.Cards;

/// <summary>
/// The card catalog tools/sync_card_art.py writes (catalog.json beside the art): per card, its printing, artist and
/// each face's Oracle text, art and scan. Looked up by full name or by any face's name, as the engine names cards
/// ("Delver of Secrets" for "Delver of Secrets // Insectile Aberration"). Read again when the file changes, so a
/// running server picks up a sync that finishes.
/// </summary>
public sealed class CardCatalog(string assetsRoot)
{
    readonly Lock _lock = new();
    Dictionary<string, JsonElement> _byName = new();
    DateTime _loaded;

    public string Path { get; } = System.IO.Path.Combine(assetsRoot, "catalog.json");

    /// <summary>Each requested name's entry (with "key", the catalog's name for it), or nothing for a name it doesn't have.</summary>
    public Dictionary<string, JsonElement> Lookup(IEnumerable<string> names)
    {
        var byName = Current();
        var found = new Dictionary<string, JsonElement>();
        foreach (var name in names.Distinct())
            if (byName.TryGetValue(DeckCatalog.Normalize(name), out var entry))
                found[name] = entry;
        return found;
    }

    public int Count => Current().Count;

    // When the file was last looked at: at most once a second. Every card lookup comes through here (the card pool asks
    // for the catalog's size on each one), and the deck library's first load looks up some two million names: asking
    // the file system each time made that load take six minutes.
    long _checked = long.MinValue;

    Dictionary<string, JsonElement> Current()
    {
        lock (_lock)
        {
            var now = Environment.TickCount64;
            if (_loaded != default && now - _checked < 1000)
                return _byName;
            _checked = now;
            if (!File.Exists(Path))
                return _byName;
            var written = File.GetLastWriteTimeUtc(Path);
            if (written == _loaded)
                return _byName;
            using var stream = File.OpenRead(Path);
            using var document = JsonDocument.Parse(stream);
            var byName = new Dictionary<string, JsonElement>();
            foreach (var card in document.RootElement.EnumerateObject())
            {
                // Each entry with its key, cloned out of the document.
                using var keyed = JsonDocument.Parse($"{{\"key\":{JsonSerializer.Serialize(card.Name)},{card.Value.GetRawText()[1..]}");
                var entry = keyed.RootElement.Clone();
                byName.TryAdd(DeckCatalog.Normalize(card.Name), entry);
                foreach (var face in card.Value.GetProperty("faces").EnumerateArray())
                    if (face.GetProperty("name").GetString() is { } faceName)
                        byName.TryAdd(DeckCatalog.Normalize(faceName), entry);
            }
            (_byName, _loaded) = (byName, written);
            return _byName;
        }
    }
}
